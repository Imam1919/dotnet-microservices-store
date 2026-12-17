extern alias CatalogApi;
extern alias IdentityApi;
extern alias OrdersApi;
extern alias PaymentsApi;

using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CatalogApi::Catalog.Api.Data;
using CatalogApi::Catalog.Api.Products;
using IdentityApi::Identity.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrdersApi::Orders.Api.Data;
using OrdersApi::Orders.Api.Orders;
using PaymentsApi::Payments.Api.Data;
using Store.Messaging;
using Store.Web;
using CatalogMessages = CatalogApi::Catalog.Api.Messages;

namespace Integration.Tests;

// What SQLite cannot show: real migrations, real locking, and messages through a real RabbitMQ.
// Needs Docker. Skip these with: dotnet test --filter Category!=Integration
[Trait("Category", "Integration")]
public class StoreTests(StoreFixture store) : IClassFixture<StoreFixture>
{
    private static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly HttpClient _customer = store.Orders.CreateClientFor(Guid.NewGuid());

    // Every test makes its own product, so the tests do not disturb each other.
    private async Task<int> CreateProduct(int stock)
    {
        var admin = store.Catalog.CreateClientFor(Guid.NewGuid(), StoreTokens.AdminRole);
        var response = await admin.PostAsJsonAsync("/api/products", new CreateProductRequest("Test product", null, 10m, stock));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ProductResponse>())!.Id;
    }

    private async Task<int> ReadStock(int productId) =>
        (await store.Catalog.CreateClient().GetFromJsonAsync<ProductResponse>($"/api/products/{productId}"))!.Stock;

    private async Task<Guid> PlaceOrder(int productId, int quantity, string paymentToken = "tok_success")
    {
        var response = await _customer.PostAsJsonAsync(
            "/api/orders", new PlaceOrderRequest(paymentToken, [new(productId, quantity)]));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<OrderResponse>(Json))!.Id;
    }

    private async Task<OrderResponse> WaitUntilFinished(Guid orderId)
    {
        for (var i = 0; i < 120; i++)
        {
            var order = await _customer.GetFromJsonAsync<OrderResponse>($"/api/orders/{orderId}", Json);
            if (order!.Status is OrderStatus.Confirmed or OrderStatus.Cancelled)
            {
                return order;
            }
            await Task.Delay(500);
        }
        throw new TimeoutException($"Order {orderId} was not finished within a minute.");
    }

    // The stock comes back a moment after the order is cancelled.
    private async Task WaitForStock(int productId, int expected)
    {
        for (var i = 0; i < 60 && await ReadStock(productId) != expected; i++)
        {
            await Task.Delay(500);
        }
        Assert.Equal(expected, await ReadStock(productId));
    }

    [Fact]
    public async Task Paid_order_travels_through_all_services()
    {
        var product = await CreateProduct(stock: 5);

        var order = await WaitUntilFinished(await PlaceOrder(product, 2));

        Assert.Equal((OrderStatus.Confirmed, 20m), (order.Status, order.Total));
        Assert.Equal(3, await ReadStock(product));
    }

    [Fact]
    public async Task Declined_payment_gives_the_stock_back()
    {
        var product = await CreateProduct(stock: 5);

        var order = await WaitUntilFinished(await PlaceOrder(product, 2, "tok_declined"));

        Assert.Equal((OrderStatus.Cancelled, "Payment failed: Card declined"), (order.Status, order.CancelReason));
        await WaitForStock(product, 5);
    }

    [Fact]
    public async Task Orders_at_the_same_moment_never_sell_more_than_the_stock()
    {
        var product = await CreateProduct(stock: 8);

        // Straight to the processor, 40 at once. The queue would hand them over one by one.
        var reserved = 0;
        await Task.WhenAll(Enumerable.Range(0, 40).Select(async _ =>
        {
            var orderId = Guid.NewGuid();
            await Receive(Guid.NewGuid(), orderId, product, quantity: 1);
            if (await store.Catalog.QueryAsync<CatalogDbContext, bool>(db =>
                db.StockReservations.AnyAsync(r => r.OrderId == orderId)))
            {
                Interlocked.Increment(ref reserved);
            }
        }));

        Assert.Equal(8, reserved);
        Assert.Equal(0, await ReadStock(product));
    }

    [Fact]
    public async Task Same_message_at_the_same_moment_takes_stock_once()
    {
        var product = await CreateProduct(stock: 10);
        var (messageId, orderId) = (Guid.NewGuid(), Guid.NewGuid());

        await Task.WhenAll(Enumerable.Range(0, 10).Select(async _ =>
        {
            try
            {
                await Receive(messageId, orderId, product, quantity: 1);
            }
            catch (DbUpdateException)
            {
                // Lost the race: the database refused the second copy. RabbitMQ would try again
                // and find the message already handled.
            }
        }));

        Assert.Equal(9, await ReadStock(product));
    }

    [Fact]
    public async Task Messages_that_keep_failing_do_not_hold_up_other_orders()
    {
        // Orders does not know these orders, so it fails on every answer about them.
        var product = await CreateProduct(stock: 100);
        for (var i = 0; i < 30; i++)
        {
            await Receive(Guid.NewGuid(), Guid.NewGuid(), product, quantity: 1);
        }

        var order = await WaitUntilFinished(await PlaceOrder(product, 1)).WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Equal(OrderStatus.Confirmed, order.Status);
    }

    // Fails when someone changes an entity and forgets to add a migration.
    [Fact]
    public async Task Migrations_match_the_code()
    {
        Assert.False(await store.Catalog.QueryAsync<CatalogDbContext, bool>(HasPendingChanges));
        Assert.False(await store.Orders.QueryAsync<OrdersDbContext, bool>(HasPendingChanges));
        Assert.False(await store.Payments.QueryAsync<PaymentsDbContext, bool>(HasPendingChanges));
        Assert.False(await store.Identity.QueryAsync<IdentityDb, bool>(HasPendingChanges));

        static Task<bool> HasPendingChanges(DbContext db) => Task.FromResult(db.Database.HasPendingModelChanges());
    }

    private async Task Receive(Guid messageId, Guid orderId, int productId, int quantity)
    {
        await using var scope = store.Catalog.Services.CreateAsyncScope();
        var message = new CatalogMessages.OrderPlaced(orderId, [new(productId, quantity)]);
        await scope.ServiceProvider.GetRequiredService<MessageProcessor<CatalogDbContext>>()
            .ProcessAsync(messageId, CatalogMessages.MessageTypes.OrderPlaced, JsonSerializer.Serialize(message, JsonSerializerOptions.Web));
    }
}
