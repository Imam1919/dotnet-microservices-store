using System.Net;
using System.Net.Http.Json;
using Catalog.Api.Products;

namespace Catalog.Tests;

// A new factory per test, so every test starts with the same 3 sample products.
public sealed class ProductEndpointsTests : IDisposable
{
    private readonly CatalogApiFactory _factory = new();
    private readonly HttpClient _client;

    public ProductEndpointsTests() => _client = _factory.CreateAdmin();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task List_returns_the_requested_page()
    {
        var result = await _client.GetFromJsonAsync<PagedResponse<ProductResponse>>("/api/products?page=2&pageSize=2");

        Assert.Equal(3, result!.TotalCount);
        Assert.Equal(3, Assert.Single(result.Items).Id);
    }

    [Fact]
    public async Task List_filters_by_name()
    {
        var result = await _client.GetFromJsonAsync<PagedResponse<ProductResponse>>("/api/products?search=mouse");

        Assert.Equal("Wireless mouse", Assert.Single(result!.Items).Name);
    }

    [Theory]
    [InlineData("/api/products?page=0")]
    [InlineData("/api/products?pageSize=1000")]
    public async Task List_rejects_bad_paging(string url)
    {
        var response = await _client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Created_product_can_be_read_back()
    {
        var created = await _client.PostAsJsonAsync("/api/products", new CreateProductRequest("Webcam", null, 199.50m, 5));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var product = await _client.GetFromJsonAsync<ProductResponse>(created.Headers.Location);
        Assert.Equal(("Webcam", 199.50m, 5), (product!.Name, product.Price, product.Stock));
    }

    [Theory]
    [InlineData("", 10, 1)]
    [InlineData("Webcam", 0, 1)]
    [InlineData("Webcam", 10, -1)]
    public async Task Invalid_product_is_rejected(string name, int price, int stock)
    {
        var response = await _client.PostAsJsonAsync("/api/products", new CreateProductRequest(name, null, price, stock));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Update_changes_the_product_but_not_its_stock()
    {
        var response = await _client.PutAsJsonAsync("/api/products/1", new UpdateProductRequest("Keyboard v2", null, 300m));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var product = await _client.GetFromJsonAsync<ProductResponse>("/api/products/1");
        Assert.Equal(("Keyboard v2", 300m, 25), (product!.Name, product.Price, product.Stock));
    }

    [Theory]
    [InlineData(1, 10, HttpStatusCode.NoContent, 35)]
    [InlineData(1, -25, HttpStatusCode.NoContent, 0)]
    [InlineData(1, -26, HttpStatusCode.Conflict, 25)]
    public async Task Stock_adjustment_never_goes_below_zero(int id, int change, HttpStatusCode expected, int stock)
    {
        var response = await _client.PostAsJsonAsync(
            $"/api/products/{id}/stock-adjustments", new AdjustStockRequest(change));

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(stock, (await _client.GetFromJsonAsync<ProductResponse>($"/api/products/{id}"))!.Stock);
    }

    [Fact]
    public async Task Deleted_product_is_gone()
    {
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync("/api/products/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/products/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync("/api/products/1")).StatusCode);
    }

    [Fact]
    public async Task Visitors_can_look_but_not_change()
    {
        var visitor = _factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync("/api/products")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync("/api/products/1")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.DeleteAsync("/api/products/1")).StatusCode);
    }

    [Fact]
    public async Task Customers_cannot_change_products()
    {
        var customer = _factory.CreateCustomer();

        HttpResponseMessage[] responses =
        [
            await customer.PostAsJsonAsync("/api/products", new CreateProductRequest("Webcam", null, 1m, 1)),
            await customer.PutAsJsonAsync("/api/products/1", new UpdateProductRequest("Cheap", null, 1m)),
            await customer.PostAsJsonAsync("/api/products/1/stock-adjustments", new AdjustStockRequest(5)),
            await customer.DeleteAsync("/api/products/1")
        ];

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));
    }

    [Fact]
    public async Task By_ids_leaves_out_unknown_products()
    {
        var products = await _client.GetFromJsonAsync<List<ProductResponse>>("/api/products/by-ids?ids=1&ids=3&ids=999");

        Assert.Equal([1, 3], products!.Select(p => p.Id).Order());
    }
}
