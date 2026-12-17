using System.Diagnostics;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace Store.Messaging;

// Sends the messages that are waiting in the outbox table.
public class OutboxPublisher<TDbContext>(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    ILogger<OutboxPublisher<TDbContext>> logger) : RabbitMqService(configuration, logger)
    where TDbContext : DbContext
{
    private const int BatchSize = 50;

    protected override async Task RunAsync(IConnection connection, CancellationToken ct)
    {
        // With confirmations on, BasicPublishAsync finishes only after RabbitMQ has stored the message.
        await using var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(
                publisherConfirmationsEnabled: true,
                publisherConfirmationTrackingEnabled: true), ct);
        await DeclareExchangeAsync(channel, ct);

        while (true)
        {
            var sent = await SendBatchAsync(channel, ct);
            if (sent < BatchSize)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), ct);
            }
        }
    }

    private async Task<int> SendBatchAsync(IChannel channel, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TDbContext>();

        var messages = await db.Set<OutboxMessage>()
            .Where(m => m.SentAt == null)
            .OrderBy(m => m.Id)
            .Take(BatchSize)
            .ToListAsync(ct);

        foreach (var message in messages)
        {
            var messageId = message.MessageId.ToString();
            using var activity = MessagingTracing.Start(
                "publish", message.Type, messageId, ActivityKind.Producer, message.TraceParent);

            await channel.BasicPublishAsync(
                Exchange,
                routingKey: message.Type,
                mandatory: true, // fail, instead of losing the message, when no queue wants it yet
                basicProperties: new BasicProperties
                {
                    MessageId = messageId,
                    ContentType = "application/json",
                    Persistent = true, // survives a RabbitMQ restart
                    Headers = new Dictionary<string, object?>
                    {
                        [MessagingTracing.Header] = activity?.Id ?? message.TraceParent
                    }
                },
                body: Encoding.UTF8.GetBytes(message.Payload),
                cancellationToken: ct);

            // A crash right here means the message is sent again later.
            // That is safe, because the receiver skips messages it already handled.
            message.SentAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct);
        }

        return messages.Count;
    }
}
