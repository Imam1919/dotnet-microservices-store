using System.ComponentModel.DataAnnotations;

namespace Catalog.Api.Products;

// What clients send and receive. Kept apart from the Product entity so the
// database can change without changing the public API.

public record CreateProductRequest(
    [Required, StringLength(200)] string Name,
    [StringLength(2000)] string? Description,
    [Range(0.01, 1_000_000)] decimal Price,
    [Range(0, 1_000_000)] int Stock);

// No stock here: orders change it all the time, so saving an old number from an
// open edit form would erase their reservations. See AdjustStockRequest.
public record UpdateProductRequest(
    [Required, StringLength(200)] string Name,
    [StringLength(2000)] string? Description,
    [Range(0.01, 1_000_000)] decimal Price);

// A change, not a new total: +10 when goods arrive, -1 when one is broken.
public record AdjustStockRequest([Range(-1_000_000, 1_000_000)] int Change);

public record ProductResponse(int Id, string Name, string? Description, decimal Price, int Stock);

public record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
