extern alias CatalogApi;
extern alias IdentityApi;
extern alias OrdersApi;
extern alias PaymentsApi;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using OrdersApi::Orders.Api.Catalog;
using Store.Testing;
using Testcontainers.MsSql;
using Testcontainers.RabbitMq;

namespace Integration.Tests;

// Starts a real SQL Server and a real RabbitMQ in Docker, and all services on top of them.
// The containers are thrown away afterwards. Your own store in Docker is not touched.
public sealed class StoreFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _sqlServer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:4-management").Build();

    public RealApi<CatalogApi::Program> Catalog { get; private set; } = null!;
    public RealApi<OrdersApi::Program> Orders { get; private set; } = null!;
    public RealApi<PaymentsApi::Program> Payments { get; private set; } = null!;
    public RealApi<IdentityApi::Program> Identity { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_sqlServer.StartAsync(), _rabbitMq.StartAsync());

        Catalog = new(ConnectionString("Catalog"), _rabbitMq.GetConnectionString());
        Payments = new(ConnectionString("Payments"), _rabbitMq.GetConnectionString());
        Identity = new(ConnectionString("Identity"), _rabbitMq.GetConnectionString());
        Orders = new(ConnectionString("Orders"), _rabbitMq.GetConnectionString(), services =>
            // Orders calls the Catalog of this test, not an address on the network.
            services.AddHttpClient<CatalogClient>().ConfigurePrimaryHttpMessageHandler(() => Catalog.Server.CreateHandler()));

        // Creating a client starts the service, which creates its database with the real migrations.
        Catalog.CreateClient();
        Payments.CreateClient();
        Identity.CreateClient();
        Orders.CreateClient();
    }

    public async Task DisposeAsync()
    {
        await Orders.DisposeAsync();
        await Payments.DisposeAsync();
        await Catalog.DisposeAsync();
        await Identity.DisposeAsync();
        await _sqlServer.DisposeAsync();
        await _rabbitMq.DisposeAsync();
    }

    private string ConnectionString(string database) =>
        new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_sqlServer.GetConnectionString())
        {
            InitialCatalog = database
        }.ConnectionString;
}

// One service with its real database and message queue. Only the login tokens are test tokens.
public class RealApi<TProgram>(string database, string rabbitMq, Action<IServiceCollection>? configure = null)
    : WebApplicationFactory<TProgram>
    where TProgram : class
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development"); // runs the migrations at startup
        builder.UseSetting("ConnectionStrings:Database", database);
        builder.UseSetting("ConnectionStrings:RabbitMq", rabbitMq);
        builder.UseSetting("Services:Catalog", "http://catalog");
        builder.ConfigureServices(services =>
        {
            services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
                options.Configuration = new OpenIdConnectConfiguration { SigningKeys = { TestTokens.Key } });
            configure?.Invoke(services);
        });
    }

    public HttpClient CreateClientFor(Guid userId, string? role = null) =>
        CreateClient().WithToken(TestTokens.Create(userId, role));

    public async Task<T> QueryAsync<TDbContext, T>(Func<TDbContext, Task<T>> query) where TDbContext : DbContext
    {
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<TDbContext>());
    }
}
