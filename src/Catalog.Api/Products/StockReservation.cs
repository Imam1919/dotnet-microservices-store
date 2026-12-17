namespace Catalog.Api.Products;

// Stock that was taken for an order. Deleted when the order is cancelled.
public class StockReservation
{
    public required Guid OrderId { get; init; }
    public required int ProductId { get; init; }
    public required int Quantity { get; init; }
}
