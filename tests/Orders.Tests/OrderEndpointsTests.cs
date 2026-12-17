using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Orders.Api.Catalog;
using Orders.Api.Orders;
using Store.Testing;

namespace Orders.Tests;

public sealed class OrderEndpointsTests : IDisposable
{
    private static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly OrdersApiFactory _factory = new();
    private readonly HttpClient _client;

    public OrderEndpointsTests() => _client = _factory.CreateCustomer();

    public void Dispose() => _factory.Dispose();

    private Task<HttpResponseMessage> Place(params PlaceOrderItem[] items) =>
        _client.PostAsJsonAsync("/api/orders", new PlaceOrderRequest("tok_success", [.. items]));

    [Fact]
    public async Task Order_uses_catalog_prices_and_starts_pending()
    {
        var response = await Place(new(1, 2), new(2, 1));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var order = await _client.GetFromJsonAsync<OrderResponse>(response.Headers.Location, Json);
        Assert.Equal(OrderStatus.Pending, order!.Status);
        Assert.Equal(617.50m, order.Total); // 2 x 249.00 + 1 x 119.50
        Assert.Equal(2, order.Items.Count);
    }

    [Fact]
    public async Task Old_order_keeps_its_price_when_the_product_changes()
    {
        var response = await Place(new PlaceOrderItem(1, 1));
        _factory.Catalog.Products[0] = new CatalogProduct(1, "Keyboard", 999m);

        var order = await _client.GetFromJsonAsync<OrderResponse>(response.Headers.Location, Json);

        Assert.Equal(249.00m, order!.Total);
    }

    [Fact]
    public async Task Same_product_twice_becomes_one_line()
    {
        var response = await Place(new(1, 2), new(1, 3));

        var order = await response.Content.ReadFromJsonAsync<OrderResponse>(Json);
        Assert.Equal(5, Assert.Single(order!.Items).Quantity);
    }

    [Fact]
    public async Task Splitting_a_product_over_lines_does_not_get_around_the_limit()
    {
        Assert.Equal(HttpStatusCode.Created, (await Place(new(1, 60), new(1, 40))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Place(new(1, 60), new(1, 41))).StatusCode);
    }

    [Fact]
    public async Task Unknown_product_is_rejected()
    {
        var response = await Place(new(1, 1), new(999, 1));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("999", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("tok_success", 0)]
    [InlineData("tok_success", 101)]
    public async Task Invalid_order_is_rejected(string paymentToken, int quantity)
    {
        var response = await _client.PostAsJsonAsync(
            "/api/orders", new PlaceOrderRequest(paymentToken, [new PlaceOrderItem(1, quantity)]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Order_without_items_is_rejected()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Place()).StatusCode);
    }

    [Fact]
    public async Task Catalog_down_or_slow_gives_503()
    {
        _factory.Catalog.Failure = new HttpRequestException("connection refused");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Place(new PlaceOrderItem(1, 1))).StatusCode);

        _factory.Catalog.Failure = new TaskCanceledException("timeout");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Place(new PlaceOrderItem(1, 1))).StatusCode);
    }

    [Fact]
    public async Task Customers_see_only_their_own_orders()
    {
        var address = (await Place(new PlaceOrderItem(1, 1))).Headers.Location;
        var stranger = _factory.CreateCustomer();

        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync(address)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync(address)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _factory.CreateAdmin().GetAsync(address)).StatusCode);

        var mine = await _client.GetFromJsonAsync<PagedResponse<OrderSummary>>("/api/orders", Json);
        var theirs = await stranger.GetFromJsonAsync<PagedResponse<OrderSummary>>("/api/orders", Json);
        Assert.Equal(249.00m, Assert.Single(mine!.Items).Total);
        Assert.Equal(0, theirs!.TotalCount);
    }

    [Fact]
    public async Task Bad_tokens_are_refused()
    {
        var user = Guid.NewGuid();
        using var otherRsa = System.Security.Cryptography.RSA.Create(2048);
        var otherKey = new Microsoft.IdentityModel.Tokens.RsaSecurityKey(otherRsa) { KeyId = "test-key" };

        string[] tokens =
        [
            "",
            "not-a-token",
            TestTokens.Create(user, role: "admin", key: otherKey), // signed by an attacker
            TestTokens.Create(user, expires: DateTime.UtcNow.AddMinutes(-5)),
            TestTokens.Create(user, audience: "another-app")
        ];

        foreach (var token in tokens)
        {
            var response = await _factory.CreateClient().WithToken(token).GetAsync("/api/orders");
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task Missing_order_gives_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/orders/{Guid.NewGuid()}")).StatusCode);
    }
}
