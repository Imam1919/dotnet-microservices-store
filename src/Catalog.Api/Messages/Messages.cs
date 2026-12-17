namespace Catalog.Api.Messages;

// Orders has its own copy of these records. What the services share is the JSON, not the code.
public static class MessageTypes
{
    public const string OrderPlaced = "order.placed";
    public const string OrderCancelled = "order.cancelled";
    public const string StockReserved = "stock.reserved";
    public const string StockRejected = "stock.rejected";
}

public record OrderPlaced(Guid OrderId, List<OrderPlacedItem> Items);
public record OrderPlacedItem(int ProductId, int Quantity);
public record OrderCancelled(Guid OrderId);

public record StockReserved(Guid OrderId);
public record StockRejected(Guid OrderId, string Reason);
