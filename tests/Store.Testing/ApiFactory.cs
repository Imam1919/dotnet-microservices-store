using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Store.Messaging;
using Store.Web;

namespace Store.Testing;

// Runs a real API in memory, with SQLite in place of SQL Server and without RabbitMQ,
// so the tests need no Docker. Step 6 adds tests against a real SQL Server.
public class ApiFactory<TProgram, TDbContext> : WebApplicationFactory<TProgram>
    where TProgram : class
    where TDbContext : DbContext
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services =>
        {
            // Stop our two RabbitMQ background services, keep the rest.
            foreach (var service in services.Where(s =>
                s.ServiceType == typeof(IHostedService) &&
                s.ImplementationType?.Assembly == typeof(OutboxMessage).Assembly).ToList())
            {
                services.Remove(service);
            }

            services.RemoveAll<DbContextOptions<TDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<TDbContext>>();
            services.AddDbContext<TDbContext>(options => options
                .UseSqlite(_connection)
                .ReplaceService<IModelCustomizer, SqliteDates>());

            // Trust the test key instead of downloading the real one from Identity.
            services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
                options.Configuration = new OpenIdConnectConfiguration { SigningKeys = { TestTokens.Key } });
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        _connection.Open(); // the in-memory database lives as long as this connection
        var host = base.CreateHost(builder);
        using var scope = host.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<TDbContext>().Database.EnsureCreated();
        return host;
    }

    public HttpClient CreateCustomer(Guid? userId = null) =>
        CreateClient().WithToken(TestTokens.Create(userId ?? Guid.NewGuid()));

    public HttpClient CreateAdmin() =>
        CreateClient().WithToken(TestTokens.Create(Guid.NewGuid(), StoreTokens.AdminRole));

    // Acts as if RabbitMQ delivered this message. False means it was a duplicate.
    public async Task<bool> ReceiveAsync<T>(string type, T message, Guid? messageId = null)
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<MessageProcessor<TDbContext>>()
            .ProcessAsync(messageId ?? Guid.NewGuid(), type, JsonSerializer.Serialize(message, JsonSerializerOptions.Web));
    }

    public async Task<T> QueryAsync<T>(Func<TDbContext, Task<T>> query)
    {
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<TDbContext>());
    }

    public Task<List<OutboxMessage>> ReadOutboxAsync() =>
        QueryAsync(db => db.Set<OutboxMessage>().OrderBy(m => m.Id).ToListAsync());

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _connection.Dispose();
    }
}
