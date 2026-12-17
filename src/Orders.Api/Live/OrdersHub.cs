using Microsoft.AspNetCore.SignalR;
using Orders.Api.Orders;
using Store.Messaging;

namespace Orders.Api.Live;

// An open connection to each browser. Customers only listen, so there are no methods to call.
public class OrdersHub : Hub
{
    public const string Path = "/api/orders/live";
}

// Tells SignalR which customer a connection belongs to.
public class UserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection) => connection.User.FindFirst("sub")?.Value;
}

public class OrderNotifier(IHubContext<OrdersHub> hub, AfterCommit afterCommit)
{
    // Sends only the id. The browser then reads the order through the normal API,
    // which already checks who may see it.
    public void OrderChanged(Order order) => afterCommit.Run(() =>
        hub.Clients.User(order.CustomerId.ToString()).SendAsync("orderChanged", order.Id));
}
