using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Catalog.Api.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Store.Web;

namespace Catalog.Api.Products;

public static class ProductEndpoints
{
    // An expression (not a method), so EF Core can turn it into SQL
    // and read only the columns we need.
    private static readonly Expression<Func<Product, ProductResponse>> ToResponse =
        p => new ProductResponse(p.Id, p.Name, p.Description, p.Price, p.Stock);

    public static void MapProductEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/products").WithTags("Products");

        // Anyone may look at the products.
        var everyone = group.MapGroup("").AllowAnonymous();
        everyone.MapGet("/", List);
        everyone.MapGet("/{id:int}", GetById);
        everyone.MapGet("/by-ids", GetByIds);

        var admins = group.MapGroup("").RequireAuthorization(StoreTokens.AdminPolicy);
        admins.MapPost("/", Create);
        admins.MapPut("/{id:int}", Update);
        admins.MapPost("/{id:int}/stock-adjustments", AdjustStock);
        admins.MapDelete("/{id:int}", Delete);
    }

    private static async Task<Ok<PagedResponse<ProductResponse>>> List(
        CatalogDbContext db,
        CancellationToken ct,
        string? search = null,
        [Range(1, 100_000)] int page = 1,
        [Range(1, 100)] int pageSize = 20)
    {
        var query = db.Products.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(p => p.Name.Contains(search.Trim()));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(p => p.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(ToResponse)
            .ToListAsync(ct);

        return TypedResults.Ok(new PagedResponse<ProductResponse>(items, page, pageSize, total));
    }

    private static async Task<Results<Ok<ProductResponse>, NotFound>> GetById(
        int id, CatalogDbContext db, CancellationToken ct)
    {
        var product = await db.Products.Where(p => p.Id == id).Select(ToResponse).FirstOrDefaultAsync(ct);
        return product is null ? TypedResults.NotFound() : TypedResults.Ok(product);
    }

    // The Orders service uses this to read many products in one call: /api/products/by-ids?ids=1&ids=2
    // Products that do not exist are simply left out.
    private static async Task<Ok<List<ProductResponse>>> GetByIds(
        [MaxLength(50)] int[] ids, CatalogDbContext db, CancellationToken ct)
    {
        var products = await db.Products.Where(p => ids.Contains(p.Id)).Select(ToResponse).ToListAsync(ct);
        return TypedResults.Ok(products);
    }

    private static async Task<Created<ProductResponse>> Create(
        CreateProductRequest request, CatalogDbContext db, CancellationToken ct)
    {
        var product = new Product
        {
            Name = request.Name.Trim(),
            Description = request.Description?.Trim(),
            Price = request.Price,
            Stock = request.Stock
        };
        db.Products.Add(product);
        await db.SaveChangesAsync(ct);

        var response = new ProductResponse(
            product.Id, product.Name, product.Description, product.Price, product.Stock);
        return TypedResults.Created($"/api/products/{product.Id}", response);
    }

    private static async Task<Results<NoContent, NotFound>> Update(
        int id, UpdateProductRequest request, CatalogDbContext db, CancellationToken ct)
    {
        var product = await db.Products.FindAsync([id], ct);
        if (product is null)
        {
            return TypedResults.NotFound();
        }

        product.Name = request.Name.Trim();
        product.Description = request.Description?.Trim();
        product.Price = request.Price;
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound>> Delete(
        int id, CatalogDbContext db, CancellationToken ct)
    {
        var deleted = await db.Products.Where(p => p.Id == id).ExecuteDeleteAsync(ct);
        return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> AdjustStock(
        int id, AdjustStockRequest request, CatalogDbContext db, CancellationToken ct)
    {
        // The database does the sum in one step, so changes at the same moment cannot overwrite each other.
        var updated = await db.Products
            .Where(p => p.Id == id && p.Stock + request.Change >= 0)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Stock, p => p.Stock + request.Change), ct);
        if (updated == 1)
        {
            return TypedResults.NoContent();
        }

        return await db.Products.AnyAsync(p => p.Id == id, ct)
            ? TypedResults.Problem("There is not enough stock for this change.",
                statusCode: StatusCodes.Status409Conflict)
            : TypedResults.NotFound();
    }
}
