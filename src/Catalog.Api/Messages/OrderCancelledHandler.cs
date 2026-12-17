using Catalog.Api.Data;
using Microsoft.EntityFrameworkCore;
using Store.Messaging;

namespace Catalog.Api.Messages;

// Undoes OrderPlacedHandler. A transaction cannot cover several services, so instead of
// rolling back we run an opposite action (a "compensation").
public class OrderCancelledHandler(CatalogDbContext db) : IMessageHandler<OrderCancelled>
{
    public async Task HandleAsync(OrderCancelled message, CancellationToken ct)
    {
        var reservations = await db.StockReservations
            .Where(r => r.OrderId == message.OrderId)
            .OrderBy(r => r.ProductId) // same order as when reserving, to avoid deadlocks
            .ToListAsync(ct);

        foreach (var reservation in reservations)
        {
            await db.Products
                .Where(p => p.Id == reservation.ProductId)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Stock, p => p.Stock + reservation.Quantity), ct);
        }

        // Without its rows, the same order cannot give stock back twice.
        db.StockReservations.RemoveRange(reservations);
    }
}
