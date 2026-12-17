using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Payments.Api.Data;
using Payments.Api.Messages;
using Payments.Api.Payments;
using Store.Testing;

namespace Payments.Tests;

public class PaymentsApiFactory : ApiFactory<Program, PaymentsDbContext>
{
    public TestGateway Gateway { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services => services.AddSingleton<IPaymentGateway>(Gateway));
    }
}

// The normal fake gateway, with a switch to make it unreachable.
public class TestGateway : IPaymentGateway
{
    private readonly FakePaymentGateway _gateway = new();

    public bool Unreachable { get; set; }

    public Task<ChargeResult> ChargeAsync(string key, decimal amount, string token, CancellationToken ct) =>
        Unreachable
            ? throw new HttpRequestException("gateway unreachable")
            : _gateway.ChargeAsync(key, amount, token, ct);
}

public sealed class PaymentTests : IDisposable
{
    private static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly PaymentsApiFactory _factory = new();
    private readonly Guid _orderId = Guid.NewGuid();

    public void Dispose() => _factory.Dispose();

    private Task<bool> RequestPayment(string token, Guid? messageId = null) =>
        _factory.ReceiveAsync(MessageTypes.PaymentRequested, new PaymentRequested(_orderId, 498m, token), messageId);

    private Task<PaymentResponse?> ReadPayment() =>
        _factory.CreateAdmin().GetFromJsonAsync<PaymentResponse>($"/api/payments/{_orderId}", Json);

    [Fact]
    public async Task Accepted_card_is_charged_once()
    {
        var messageId = Guid.NewGuid();

        Assert.True(await RequestPayment("tok_success", messageId));
        Assert.False(await RequestPayment("tok_success", messageId));

        var payment = await ReadPayment();
        Assert.Equal((PaymentStatus.Succeeded, 498m), (payment!.Status, payment.Amount));
        Assert.Equal(MessageTypes.PaymentSucceeded, Assert.Single(await _factory.ReadOutboxAsync()).Type);
    }

    [Fact]
    public async Task Declined_card_is_recorded_and_reported()
    {
        await RequestPayment("tok_declined");

        var payment = await ReadPayment();
        Assert.Equal((PaymentStatus.Failed, "Card declined"), (payment!.Status, payment.FailureReason));
        Assert.Equal(MessageTypes.PaymentFailed, Assert.Single(await _factory.ReadOutboxAsync()).Type);
    }

    [Fact]
    public async Task Unreachable_gateway_saves_nothing_so_the_message_can_be_tried_again()
    {
        var messageId = Guid.NewGuid();

        _factory.Gateway.Unreachable = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => RequestPayment("tok_success", messageId));
        Assert.Empty(await _factory.ReadOutboxAsync());

        _factory.Gateway.Unreachable = false;
        Assert.True(await RequestPayment("tok_success", messageId));
        Assert.Equal(PaymentStatus.Succeeded, (await ReadPayment())!.Status);
    }

    [Fact]
    public async Task Order_cannot_be_paid_twice()
    {
        await RequestPayment("tok_success");

        await Assert.ThrowsAsync<DbUpdateException>(() => RequestPayment("tok_success")); // a new message id
    }

    [Fact]
    public async Task Unknown_order_gives_404()
    {
        var response = await _factory.CreateAdmin().GetAsync($"/api/payments/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Only_admins_may_read_payments()
    {
        var url = $"/api/payments/{_orderId}";

        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _factory.CreateCustomer().GetAsync(url)).StatusCode);
    }
}
