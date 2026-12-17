using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Store.Messaging;

public interface IMessageHandler<in T>
{
    // Runs inside a database transaction. Change data and call AddToOutbox;
    // saving and committing is done by MessageProcessor.
    Task HandleAsync(T message, CancellationToken ct);
}

// Knows which handler belongs to which message type, such as "order.placed".
public class MessageHandlers(IServiceCollection services)
{
    private readonly Dictionary<string, Func<IServiceProvider, string, CancellationToken, Task>> _handlers = [];

    public IReadOnlyCollection<string> Types => _handlers.Keys;

    public MessageHandlers Handle<TMessage, THandler>(string type)
        where THandler : class, IMessageHandler<TMessage>
    {
        services.AddScoped<THandler>();
        _handlers.Add(type, (provider, json, ct) =>
        {
            var message = JsonSerializer.Deserialize<TMessage>(json, JsonSerializerOptions.Web)
                ?? throw new JsonException("The message is empty.");
            return provider.GetRequiredService<THandler>().HandleAsync(message, ct);
        });
        return this;
    }

    internal Task InvokeAsync(string type, IServiceProvider provider, string json, CancellationToken ct) =>
        _handlers.TryGetValue(type, out var handler)
            ? handler(provider, json, ct)
            : throw new NotSupportedException($"No handler for message type '{type}'.");
}

// Handles each message once, even when RabbitMQ delivers it several times.
public class MessageProcessor<TDbContext>(
    TDbContext db, MessageHandlers handlers, IServiceProvider provider, AfterCommit afterCommit)
    where TDbContext : DbContext
{
    // Returns false when the message was already handled before.
    public async Task<bool> ProcessAsync(Guid messageId, string type, string json, CancellationToken ct = default)
    {
        // Retries the whole transaction when the database connection drops for a moment.
        var strategy = db.Database.CreateExecutionStrategy();
        var isNew = await strategy.ExecuteAsync(async token =>
        {
            db.ChangeTracker.Clear();
            afterCommit.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(token);

            if (await db.Set<ProcessedMessage>().AnyAsync(m => m.MessageId == messageId, token))
            {
                return false;
            }

            // One transaction holds: "I handled this message", the handler's changes, and its replies.
            // Either all of it is saved, or none of it and the message is tried again.
            db.Add(new ProcessedMessage { MessageId = messageId });
            await db.SaveChangesAsync(token);

            await handlers.InvokeAsync(type, provider, json, token);
            await db.SaveChangesAsync(token);

            await transaction.CommitAsync(token);
            return true;
        }, ct);

        await afterCommit.RunAllAsync();
        return isNew;
    }
}
