using Microsoft.EntityFrameworkCore;
using Orders.Api.Data;
using Orders.Api.Live;
using Store.Messaging;

namespace Orders.Api.Messages;

public class PaymentSucceededHandler(OrdersDbContext db, OrderNotifier notifier) : IMessageHandler<PaymentSucceeded>
{
    public async Task HandleAsync(PaymentSucceeded message, CancellationToken ct)
    {
        var order = await db.Orders.SingleAsync(o => o.Id == message.OrderId, ct);
        order.Confirm();
        notifier.OrderChanged(order);
    }
}

public class PaymentFailedHandler(OrdersDbContext db, OrderNotifier notifier) : IMessageHandler<PaymentFailed>
{
    public async Task HandleAsync(PaymentFailed message, CancellationToken ct)
    {
        var order = await db.Orders.SingleAsync(o => o.Id == message.OrderId, ct);
        order.Cancel($"Payment failed: {message.Reason}");

        // Catalog is still holding the stock for this order. Tell it to give it back.
        db.AddToOutbox(MessageTypes.OrderCancelled, new OrderCancelled(order.Id));
        notifier.OrderChanged(order);
    }
}
