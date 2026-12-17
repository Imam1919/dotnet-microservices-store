using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Store.Messaging;

public record MessagingOptions(string QueueName);

// Receives messages from this service's queue and passes them to MessageProcessor.
public class MessageConsumer<TDbContext>(
    IServiceScopeFactory scopes,
    MessageHandlers handlers,
    MessagingOptions options,
    IConfiguration configuration,
    ILogger<MessageConsumer<TDbContext>> logger) : RabbitMqService(configuration, logger)
    where TDbContext : DbContext
{
    private const int MaxRetries = 5;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);
    private const string RetryHeader = "x-store-retries";

    private string RetryQueue => $"{options.QueueName}.retry";
    private string DeadLetterQueue => $"{options.QueueName}.dead";

    protected override async Task RunAsync(IConnection connection, CancellationToken ct)
    {
        await using var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(
                publisherConfirmationsEnabled: true,
                publisherConfirmationTrackingEnabled: true), ct);

        await DeclareExchangeAsync(channel, ct);
        await DeclareQueueAsync(channel, options.QueueName, ct);
        await DeclareQueueAsync(channel, DeadLetterQueue, ct);

        // Nobody reads the retry queue. After the delay RabbitMQ itself moves the message back
        // to the main queue, so a failing message never keeps the others waiting.
        await DeclareQueueAsync(channel, RetryQueue, ct, new()
        {
            ["x-message-ttl"] = (long)RetryDelay.TotalMilliseconds,
            ["x-dead-letter-exchange"] = "",
            ["x-dead-letter-routing-key"] = options.QueueName,
            ["x-dead-letter-strategy"] = "at-least-once", // do not lose it while moving it
            ["x-overflow"] = "reject-publish" // required by at-least-once
        });
        foreach (var type in handlers.Types)
        {
            await channel.QueueBindAsync(options.QueueName, Exchange, routingKey: type, cancellationToken: ct);
        }

        // Completes when the connection is lost, so the base class can connect again.
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        channel.ChannelShutdownAsync += (_, reason) =>
        {
            closed.TrySetException(new IOException($"Channel closed: {reason.ReplyText}"));
            return Task.CompletedTask;
        };

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            try
            {
                await ReceiveAsync(channel, delivery, ct);
            }
            catch (Exception ex)
            {
                // Not acknowledged, so RabbitMQ delivers the message again after we reconnect.
                closed.TrySetException(ex);
            }
        };

        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 10, global: false, ct);
        await channel.BasicConsumeAsync(options.QueueName, autoAck: false, consumer, ct);
        logger.LogInformation("Listening on queue {Queue}", options.QueueName);

        await closed.Task.WaitAsync(ct);
    }

    private static Task DeclareQueueAsync(
        IChannel channel, string queue, CancellationToken ct, Dictionary<string, object?>? arguments = null) =>
        channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?>(arguments ?? []) { ["x-queue-type"] = "quorum" },
            cancellationToken: ct);

    private async Task ReceiveAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken ct)
    {
        // The type is a header after a retry, because the routing key is then the queue name.
        var type = ReadHeader(delivery, "x-store-type") ?? delivery.RoutingKey;
        var id = delivery.BasicProperties.MessageId;
        var body = delivery.Body.ToArray();
        var traceParent = ReadHeader(delivery, MessagingTracing.Header);

        using var activity = MessagingTracing.Start("handle", type, id, ActivityKind.Consumer, traceParent);

        try
        {
            if (!Guid.TryParse(id, out var messageId))
            {
                throw new NotSupportedException("The message has no valid MessageId.");
            }

            await using var scope = scopes.CreateAsyncScope();
            var processor = scope.ServiceProvider.GetRequiredService<MessageProcessor<TDbContext>>();
            var isNew = await processor.ProcessAsync(messageId, type, Encoding.UTF8.GetString(body), ct);
            logger.LogInformation("{Result} {Type} {MessageId}", isNew ? "Handled" : "Skipped duplicate", type, id);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            var retries = int.TryParse(ReadHeader(delivery, RetryHeader), out var r) ? r : 0;

            // Trying again cannot repair a message we do not understand.
            var hopeless = ex is JsonException or NotSupportedException;
            if (hopeless || retries >= MaxRetries)
            {
                logger.LogError(ex, "Moved {Type} {MessageId} to {Queue}", type, id, DeadLetterQueue);
                await SendToQueueAsync(channel, DeadLetterQueue, type, id, body, traceParent, retries, ct);
            }
            else
            {
                logger.LogWarning(ex, "{Type} {MessageId} failed, trying again in {Delay}s",
                    type, id, RetryDelay.TotalSeconds);
                await SendToQueueAsync(channel, RetryQueue, type, id, body, traceParent, retries + 1, ct);
            }
        }

        // Only now may RabbitMQ forget the message.
        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, ct);
    }

    private static async Task SendToQueueAsync(
        IChannel channel, string queue, string type, string? id, byte[] body,
        string? traceParent, int retries, CancellationToken ct) =>
        await channel.BasicPublishAsync(
            exchange: "", routingKey: queue, mandatory: true,
            basicProperties: new BasicProperties
            {
                MessageId = id,
                ContentType = "application/json",
                Persistent = true,
                Headers = new Dictionary<string, object?>
                {
                    ["x-store-type"] = type,
                    [MessagingTracing.Header] = traceParent,
                    [RetryHeader] = retries.ToString()
                }
            },
            body: body, cancellationToken: ct);

    private static string? ReadHeader(BasicDeliverEventArgs delivery, string name) =>
        delivery.BasicProperties.Headers?.TryGetValue(name, out var value) == true && value is byte[] bytes
            ? Encoding.UTF8.GetString(bytes)
            : null;
}
