using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Store.Messaging;

public static class MessagingSetup
{
    public static IServiceCollection AddMessaging<TDbContext>(
        this IServiceCollection services, string queueName, Action<MessageHandlers> configure)
        where TDbContext : DbContext
    {
        var handlers = new MessageHandlers(services);
        configure(handlers);

        services.AddSingleton(handlers);
        services.AddSingleton(new MessagingOptions(queueName));
        services.AddScoped<AfterCommit>();
        services.AddScoped<MessageProcessor<TDbContext>>();
        services.AddHostedService<MessageConsumer<TDbContext>>();
        services.AddHostedService<OutboxPublisher<TDbContext>>();
        return services;
    }
}
