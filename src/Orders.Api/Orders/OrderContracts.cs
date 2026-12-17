using System.ComponentModel.DataAnnotations;

namespace Orders.Api.Orders;

// There is no price and no customer here on purpose. The server looks up what things cost,
// and the login token says who is ordering.
//
// PaymentToken comes from the payment company's form in the browser. Our servers never see
// a card number. The fake gateway accepts "tok_success" and declines everything else.
public record PlaceOrderRequest(
    [Required, StringLength(200)] string PaymentToken,
    [Required, MinLength(1), MaxLength(50)] List<PlaceOrderItem> Items);

public record PlaceOrderItem(
    [Range(1, int.MaxValue)] int ProductId,
    [Range(1, PlaceOrderItem.MaxQuantity)] int Quantity)
{
    public const int MaxQuantity = 100; // per product in one order
}

public record OrderResponse(
    Guid Id,
    string CustomerEmail,
    OrderStatus Status,
    string? CancelReason,
    DateTimeOffset CreatedAt,
    decimal Total,
    IReadOnlyList<OrderItemResponse> Items)
{
    public static OrderResponse From(Order order) => new(
        order.Id,
        order.CustomerEmail,
        order.Status,
        order.CancelReason,
        order.CreatedAt,
        order.Total,
        order.Items
            .Select(i => new OrderItemResponse(i.ProductId, i.ProductName, i.UnitPrice, i.Quantity))
            .ToList());
}

public record OrderSummary(Guid Id, OrderStatus Status, DateTimeOffset CreatedAt, decimal Total);

public record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public record OrderItemResponse(int ProductId, string ProductName, decimal UnitPrice, int Quantity);
