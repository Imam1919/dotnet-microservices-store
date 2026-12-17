using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Orders.Api.Catalog;
using Orders.Api.Data;
using Orders.Api.Messages;
using Store.Messaging;
using Store.Web;

namespace Orders.Api.Orders;

public static class OrderEndpoints
{
    public static void MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/orders").WithTags("Orders");

        // No rules here: the default already demands a login (see AddStoreAuthentication).
        group.MapPost("/", Place);
        group.MapGet("/", ListMine);
        group.MapGet("/{id:guid}", GetById);
    }

    private static async Task<Results<Created<OrderResponse>, ValidationProblem, ProblemHttpResult>> Place(
        PlaceOrderRequest request,
        ClaimsPrincipal user,
        OrdersDbContext db,
        CatalogClient catalog,
        TimeProvider clock,
        ILogger<Order> logger,
        CancellationToken ct)
    {
        // The same product sent twice becomes one line with the quantities added.
        var quantities = request.Items
            .GroupBy(i => i.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity));

        // Each line was already checked, but several lines together can still pass the limit.
        if (quantities.Values.Any(quantity => quantity > PlaceOrderItem.MaxQuantity))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["items"] = [$"An order can have at most {PlaceOrderItem.MaxQuantity} of each product."]
            });
        }

        Dictionary<int, CatalogProduct> products;
        try
        {
            products = await catalog.GetProductsAsync(quantities.Keys, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException ||
                                   ex is TaskCanceledException && !ct.IsCancellationRequested)
        {
            // Catalog is down or too slow. Say so clearly instead of answering 500.
            logger.LogWarning(ex, "Catalog could not be reached while placing an order");
            return TypedResults.Problem(
                "Product information is not available right now. Please try again.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        var unknown = quantities.Keys.Where(id => !products.ContainsKey(id)).ToList();
        if (unknown.Count > 0)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["items"] = [$"Unknown product: {string.Join(", ", unknown)}"]
            });
        }

        var items = quantities.Select(q => new OrderItem
        {
            ProductId = q.Key,
            ProductName = products[q.Key].Name,
            UnitPrice = products[q.Key].Price,
            Quantity = q.Value
        });

        var order = Order.Create(
            user.GetUserId(), user.GetEmail(), request.PaymentToken, items, clock.GetUtcNow());
        Activity.Current?.SetTag("order.id", order.Id); // find the trace of an order in Jaeger
        db.Orders.Add(order);

        // One SaveChanges is one transaction: the order and its message are saved together.
        // Catalog answers later, so the customer gets the order back as Pending.
        db.AddToOutbox(MessageTypes.OrderPlaced, new OrderPlaced(
            order.Id,
            order.Items.Select(i => new OrderPlacedItem(i.ProductId, i.Quantity)).ToList()));
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/api/orders/{order.Id}", OrderResponse.From(order));
    }

    private static async Task<Ok<PagedResponse<OrderSummary>>> ListMine(
        ClaimsPrincipal user,
        OrdersDbContext db,
        CancellationToken ct,
        [Range(1, 100_000)] int page = 1,
        [Range(1, 100)] int pageSize = 20)
    {
        var customerId = user.GetUserId();
        var query = db.Orders.Where(o => o.CustomerId == customerId);

        var total = await query.CountAsync(ct);
        var orders = await query
            .OrderByDescending(o => o.CreatedAt).ThenBy(o => o.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(o => new OrderSummary(o.Id, o.Status, o.CreatedAt, o.Total))
            .ToListAsync(ct);

        return TypedResults.Ok(new PagedResponse<OrderSummary>(orders, page, pageSize, total));
    }

    private static async Task<Results<Ok<OrderResponse>, NotFound>> GetById(
        Guid id, ClaimsPrincipal user, OrdersDbContext db, CancellationToken ct)
    {
        var order = await db.Orders.AsNoTracking()
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        // For someone else's order the answer is also "not found", because
        // "not allowed" would confirm that the order exists.
        var mayRead = order is not null &&
            (order.CustomerId == user.GetUserId() || user.IsInRole(StoreTokens.AdminRole));

        return mayRead ? TypedResults.Ok(OrderResponse.From(order!)) : TypedResults.NotFound();
    }
}
