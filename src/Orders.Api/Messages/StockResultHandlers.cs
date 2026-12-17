using Microsoft.EntityFrameworkCore;
using Orders.Api.Data;
using Orders.Api.Live;
using Store.Messaging;

namespace Orders.Api.Messages;

public class StockReservedHandler(OrdersDbContext db, OrderNotifier notifier) : IMessageHandler<StockReserved>
{
    public async Task HandleAsync(StockReserved message, CancellationToken ct)
    {
        var order = await db.Orders.SingleAsync(o => o.Id == message.OrderId, ct);
        order.MarkStockReserved();
        db.AddToOutbox(MessageTypes.PaymentRequested,
            new PaymentRequested(order.Id, order.Total, order.PaymentToken));
        notifier.OrderChanged(order);
    }
}

public class StockRejectedHandler(OrdersDbContext db, OrderNotifier notifier) : IMessageHandler<StockRejected>
{
    public async Task HandleAsync(StockRejected message, CancellationToken ct)
    {
        var order = await db.Orders.SingleAsync(o => o.Id == message.OrderId, ct);
        order.Cancel(message.Reason); // nothing was reserved, so there is nothing to give back
        notifier.OrderChanged(order);
    }
}
