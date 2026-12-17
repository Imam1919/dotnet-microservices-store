using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace Store.Messaging;

// A background task that keeps a connection to RabbitMQ. When the connection fails,
// it waits a little and connects again, so RabbitMQ may start late or restart.
public abstract class RabbitMqService(IConfiguration configuration, ILogger logger) : BackgroundService
{
    protected const string Exchange = "store.events";
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(5);

    protected abstract Task RunAsync(IConnection connection, CancellationToken ct);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var factory = new ConnectionFactory
                {
                    Uri = new Uri(configuration.GetConnectionString("RabbitMq")
                        ?? throw new InvalidOperationException("The connection string RabbitMq is missing.")),
                    AutomaticRecoveryEnabled = false // this loop does it, in a way that is easy to follow
                };
                await using var connection = await factory.CreateConnectionAsync(stoppingToken);
                await RunAsync(connection, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning("RabbitMQ problem, trying again in {Seconds}s: {Error}",
                    ReconnectDelay.TotalSeconds, ex.Message);
            }

            try { await Task.Delay(ReconnectDelay, stoppingToken); }
            catch (OperationCanceledException) { return; }
        }
    }

    protected static Task DeclareExchangeAsync(IChannel channel, CancellationToken ct) =>
        channel.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, durable: true, cancellationToken: ct);
}
