namespace Orders.Api.Orders;

public enum OrderStatus
{
    Pending,       // saved, waiting for Catalog to reserve the stock
    StockReserved, // waiting for the payment
    Confirmed,     // paid
    Cancelled      // no stock, or the payment failed
}

// The setters are private, so an order can only be created through Create()
// and can never be in a state that makes no sense (no items, wrong total...).
public class Order
{
    private readonly List<OrderItem> _items = [];

    private Order() { } // used by EF Core

    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public string CustomerEmail { get; private set; } = "";
    public OrderStatus Status { get; private set; }
    public string PaymentToken { get; private set; } = "";
    public string? CancelReason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public decimal Total { get; private set; }
    public IReadOnlyList<OrderItem> Items => _items;

    public static Order Create(
        Guid customerId, string customerEmail, string paymentToken, IEnumerable<OrderItem> items, DateTimeOffset now)
    {
        var order = new Order
        {
            Id = Guid.NewGuid(), // random, so nobody can guess another order's address
            CustomerId = customerId,
            CustomerEmail = customerEmail,
            PaymentToken = paymentToken,
            Status = OrderStatus.Pending,
            CreatedAt = now
        };

        order._items.AddRange(items);
        if (order._items.Count == 0)
        {
            throw new ArgumentException("An order needs at least one item.", nameof(items));
        }

        order.Total = order._items.Sum(i => i.UnitPrice * i.Quantity);
        return order;
    }

    public void MarkStockReserved()
    {
        EnsureStatusIs(OrderStatus.Pending);
        Status = OrderStatus.StockReserved;
    }

    public void Confirm()
    {
        EnsureStatusIs(OrderStatus.StockReserved);
        Status = OrderStatus.Confirmed;
    }

    public void Cancel(string reason)
    {
        EnsureStatusIs(OrderStatus.Pending, OrderStatus.StockReserved);
        Status = OrderStatus.Cancelled;
        CancelReason = reason;
    }

    private void EnsureStatusIs(params OrderStatus[] allowed)
    {
        if (!allowed.Contains(Status))
        {
            throw new InvalidOperationException(
                $"Order {Id} is {Status}, but this step needs {string.Join(" or ", allowed)}.");
        }
    }
}

// The name and price are copied from Catalog at the moment of purchase.
// If the product changes later, old orders must stay as they were.
public class OrderItem
{
    public int Id { get; private set; }
    public required int ProductId { get; init; }
    public required string ProductName { get; init; }
    public required decimal UnitPrice { get; init; }
    public required int Quantity { get; init; }
}
