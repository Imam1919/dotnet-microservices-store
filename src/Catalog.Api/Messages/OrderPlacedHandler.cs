using Catalog.Api.Data;
using Catalog.Api.Products;
using Microsoft.EntityFrameworkCore;
using Store.Messaging;

namespace Catalog.Api.Messages;

// Reserves the stock for a whole order, or for none of it.
public class OrderPlacedHandler(CatalogDbContext db) : IMessageHandler<OrderPlaced>
{
    private const string BeforeReserving = "BeforeReserving";

    public async Task HandleAsync(OrderPlaced order, CancellationToken ct)
    {
        var transaction = db.Database.CurrentTransaction
            ?? throw new InvalidOperationException("Reserving stock needs a transaction.");
        await transaction.CreateSavepointAsync(BeforeReserving, ct);

        var unavailable = new List<int>();

        // Always in the same order, so two orders never wait for each other's rows (a deadlock).
        foreach (var item in order.Items.OrderBy(i => i.ProductId))
        {
            // Checks and takes the stock in one SQL statement. Reading the stock first and
            // saving later would let two orders both take the last item.
            var updated = await db.Products
                .Where(p => p.Id == item.ProductId && p.Stock >= item.Quantity)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Stock, p => p.Stock - item.Quantity), ct);

            if (updated == 0)
            {
                unavailable.Add(item.ProductId);
            }
        }

        if (unavailable.Count == 0)
        {
            // Remember what was taken, so a cancelled order gives back exactly that.
            db.StockReservations.AddRange(order.Items.Select(i => new StockReservation
            {
                OrderId = order.OrderId,
                ProductId = i.ProductId,
                Quantity = i.Quantity
            }));
            db.AddToOutbox(MessageTypes.StockReserved, new StockReserved(order.OrderId));
            return;
        }

        // Give back what was already taken for this order, then tell Orders.
        await transaction.RollbackToSavepointAsync(BeforeReserving, ct);
        var names = await db.Products
            .Where(p => unavailable.Contains(p.Id))
            .OrderBy(p => p.Id)
            .Select(p => p.Name)
            .ToListAsync(ct);
        var reason = $"Not enough stock: {string.Join(", ", names)}";
        db.AddToOutbox(MessageTypes.StockRejected, new StockRejected(
            order.OrderId, reason.Length > 400 ? reason[..400] : reason)); // Orders stores at most 500
    }
}
