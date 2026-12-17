using Catalog.Api.Messages;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Tests;

// Sample stock: product 1 has 25, product 2 has 40, product 3 has 8.
public sealed class StockReservationTests : IDisposable
{
    private readonly CatalogApiFactory _factory = new();
    private readonly Guid _orderId = Guid.NewGuid();

    public void Dispose() => _factory.Dispose();

    private Task<bool> PlaceOrder(Guid messageId, params OrderPlacedItem[] items) =>
        _factory.ReceiveAsync(MessageTypes.OrderPlaced, new OrderPlaced(_orderId, [.. items]), messageId);

    private Task<bool> CancelOrder() =>
        _factory.ReceiveAsync(MessageTypes.OrderCancelled, new OrderCancelled(_orderId));

    private Task<List<int>> ReadStock() =>
        _factory.QueryAsync(db => db.Products.OrderBy(p => p.Id).Select(p => p.Stock).ToListAsync());

    private async Task<string[]> ReadReplies() =>
        (await _factory.ReadOutboxAsync()).Select(m => m.Type).ToArray();

    [Fact]
    public async Task Enough_stock_is_reserved()
    {
        await PlaceOrder(Guid.NewGuid(), new(1, 5), new(3, 8));

        Assert.Equal([20, 40, 0], await ReadStock());
        Assert.Equal([MessageTypes.StockReserved], await ReadReplies());
    }

    [Fact]
    public async Task One_missing_product_means_nothing_is_reserved()
    {
        await PlaceOrder(Guid.NewGuid(), new(1, 5), new(3, 9));

        Assert.Equal([25, 40, 8], await ReadStock());
        Assert.Equal([MessageTypes.StockRejected], await ReadReplies());
    }

    [Fact]
    public async Task Same_message_twice_takes_stock_once()
    {
        var messageId = Guid.NewGuid();

        Assert.True(await PlaceOrder(messageId, new OrderPlacedItem(1, 5)));
        Assert.False(await PlaceOrder(messageId, new OrderPlacedItem(1, 5)));

        Assert.Equal([20, 40, 8], await ReadStock());
        Assert.Single(await ReadReplies());
    }

    [Fact]
    public async Task Cancelled_order_gives_its_stock_back_once()
    {
        await PlaceOrder(Guid.NewGuid(), new(1, 5), new(3, 2));
        Assert.Equal([20, 40, 6], await ReadStock());

        await CancelOrder();
        await CancelOrder(); // a different message for the same order

        Assert.Equal([25, 40, 8], await ReadStock());
    }

    [Fact]
    public async Task Cancelling_an_order_that_reserved_nothing_changes_nothing()
    {
        await PlaceOrder(Guid.NewGuid(), new OrderPlacedItem(3, 9)); // rejected
        await CancelOrder();

        Assert.Equal([25, 40, 8], await ReadStock());
    }
}
