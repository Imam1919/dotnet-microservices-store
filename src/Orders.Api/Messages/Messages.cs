namespace Orders.Api.Messages;

// Catalog and Payments have their own copies of these records. What the services share is the JSON, not the code.
public static class MessageTypes
{
    public const string OrderPlaced = "order.placed";
    public const string OrderCancelled = "order.cancelled";
    public const string StockReserved = "stock.reserved";
    public const string StockRejected = "stock.rejected";
    public const string PaymentRequested = "payment.requested";
    public const string PaymentSucceeded = "payment.succeeded";
    public const string PaymentFailed = "payment.failed";
}

public record OrderPlaced(Guid OrderId, List<OrderPlacedItem> Items);
public record OrderPlacedItem(int ProductId, int Quantity);
public record OrderCancelled(Guid OrderId);

public record StockReserved(Guid OrderId);
public record StockRejected(Guid OrderId, string Reason);

public record PaymentRequested(Guid OrderId, decimal Amount, string PaymentToken);
public record PaymentSucceeded(Guid OrderId);
public record PaymentFailed(Guid OrderId, string Reason);
