namespace Orders.Api.Catalog;

// Only the fields Orders needs. Each service keeps its own small model of the
// other one, so there is no shared library tying them together.
public record CatalogProduct(int Id, string Name, decimal Price);

public class CatalogClient(HttpClient http)
{
    public async Task<Dictionary<int, CatalogProduct>> GetProductsAsync(
        IEnumerable<int> ids, CancellationToken ct)
    {
        var query = string.Join('&', ids.Select(id => $"ids={id}"));
        var products = await http.GetFromJsonAsync<List<CatalogProduct>>($"/api/products/by-ids?{query}", ct);
        return (products ?? []).ToDictionary(p => p.Id);
    }
}
