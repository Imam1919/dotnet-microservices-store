using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Orders.Api.Messages;
using Orders.Api.Orders;
using Store.Messaging;

namespace Orders.Tests;

public sealed class OrderMessagesTests : IDisposable
{
    private readonly OrdersApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private async Task<Order> PlaceOrder()
    {
        var response = await _factory.CreateCustomer().PostAsJsonAsync(
            "/api/orders", new PlaceOrderRequest("tok_success", [new(1, 2)]));
        response.EnsureSuccessStatusCode();
        return await ReadOrder();
    }

    private Task<Order> ReadOrder() => _factory.QueryAsync(db => db.Orders.AsNoTracking().SingleAsync());

    private async Task<T> LastMessage<T>(string type)
    {
        var last = (await _factory.ReadOutboxAsync())[^1];
        Assert.Equal(type, last.Type);
        return JsonSerializer.Deserialize<T>(last.Payload, JsonSerializerOptions.Web)!;
    }

    [Fact]
    public async Task Placing_an_order_saves_its_message_too()
    {
        var order = await PlaceOrder();

        var message = await LastMessage<OrderPlaced>(MessageTypes.OrderPlaced);
        Assert.Equal(order.Id, message.OrderId);
        Assert.Equal(new OrderPlacedItem(1, 2), Assert.Single(message.Items));
    }

    [Fact]
    public async Task Reserved_stock_asks_for_the_payment_once()
    {
        var order = await PlaceOrder();
        var messageId = Guid.NewGuid();

        Assert.True(await _factory.ReceiveAsync(MessageTypes.StockReserved, new StockReserved(order.Id), messageId));
        Assert.False(await _factory.ReceiveAsync(MessageTypes.StockReserved, new StockReserved(order.Id), messageId));

        Assert.Equal(OrderStatus.StockReserved, (await ReadOrder()).Status);
        Assert.Equal(new PaymentRequested(order.Id, 498.00m, "tok_success"),
            await LastMessage<PaymentRequested>(MessageTypes.PaymentRequested));
        Assert.Equal(2, (await _factory.ReadOutboxAsync()).Count); // order.placed + one payment.requested
    }

    [Fact]
    public async Task Rejected_stock_cancels_the_order_with_a_reason()
    {
        var order = await PlaceOrder();

        await _factory.ReceiveAsync(MessageTypes.StockRejected, new StockRejected(order.Id, "Not enough stock"));

        var saved = await ReadOrder();
        Assert.Equal((OrderStatus.Cancelled, "Not enough stock"), (saved.Status, saved.CancelReason));
    }

    [Fact]
    public async Task Successful_payment_confirms_the_order()
    {
        var order = await PlaceOrder();
        await _factory.ReceiveAsync(MessageTypes.StockReserved, new StockReserved(order.Id));

        await _factory.ReceiveAsync(MessageTypes.PaymentSucceeded, new PaymentSucceeded(order.Id));

        Assert.Equal(OrderStatus.Confirmed, (await ReadOrder()).Status);
    }

    [Fact]
    public async Task Failed_payment_cancels_the_order_and_tells_catalog()
    {
        var order = await PlaceOrder();
        await _factory.ReceiveAsync(MessageTypes.StockReserved, new StockReserved(order.Id));

        await _factory.ReceiveAsync(MessageTypes.PaymentFailed, new PaymentFailed(order.Id, "Card declined"));

        var saved = await ReadOrder();
        Assert.Equal((OrderStatus.Cancelled, "Payment failed: Card declined"), (saved.Status, saved.CancelReason));
        Assert.Equal(new OrderCancelled(order.Id), await LastMessage<OrderCancelled>(MessageTypes.OrderCancelled));
    }

    [Fact]
    public async Task Confirmed_order_cannot_be_cancelled_by_a_late_message()
    {
        var order = await PlaceOrder();
        await _factory.ReceiveAsync(MessageTypes.StockReserved, new StockReserved(order.Id));
        await _factory.ReceiveAsync(MessageTypes.PaymentSucceeded, new PaymentSucceeded(order.Id));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _factory.ReceiveAsync(MessageTypes.PaymentFailed, new PaymentFailed(order.Id, "late")));

        Assert.Equal(OrderStatus.Confirmed, (await ReadOrder()).Status);
    }

    [Fact]
    public async Task Failed_message_is_not_marked_as_handled()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _factory.ReceiveAsync(MessageTypes.StockReserved, new StockReserved(Guid.NewGuid())));

        Assert.Equal(0, await _factory.QueryAsync(db => db.Set<ProcessedMessage>().CountAsync()));
    }
}
