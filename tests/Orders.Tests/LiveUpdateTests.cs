using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Orders.Api.Live;
using Orders.Api.Messages;
using Orders.Api.Orders;
using Store.Testing;

namespace Orders.Tests;

public sealed class LiveUpdateTests : IDisposable
{
    private readonly OrdersApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private async Task<(HubConnection Connection, List<Guid> Received)> Connect(Guid userId)
    {
        var received = new List<Guid>();
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(_factory.Server.BaseAddress, OrdersHub.Path), options =>
            {
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(TestTokens.Create(userId));
            })
            .Build();
        connection.On<Guid>("orderChanged", id => { lock (received) received.Add(id); });
        await connection.StartAsync();
        return (connection, received);
    }

    [Fact]
    public async Task Only_the_owner_hears_about_a_changed_order()
    {
        var ownerId = Guid.NewGuid();
        var owner = await Connect(ownerId);
        var stranger = await Connect(Guid.NewGuid());
        await using var _ = owner.Connection;
        await using var __ = stranger.Connection;

        var response = await _factory.CreateCustomer(ownerId).PostAsJsonAsync(
            "/api/orders", new PlaceOrderRequest("tok_success", [new(1, 1)]));
        var orderId = Guid.Parse(response.Headers.Location!.ToString().Split('/')[^1]);
        await _factory.ReceiveAsync(MessageTypes.StockReserved, new StockReserved(orderId));

        for (var i = 0; i < 50 && owner.Received.Count == 0; i++) await Task.Delay(100);
        Assert.Equal([orderId], owner.Received);
        Assert.Empty(stranger.Received);
    }

    [Fact]
    public async Task Visitors_cannot_listen()
    {
        var response = await _factory.CreateClient().PostAsync($"{OrdersHub.Path}/negotiate?negotiateVersion=1", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
