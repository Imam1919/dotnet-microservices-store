using Payments.Api.Data;
using Payments.Api.Payments;
using Store.Messaging;

namespace Payments.Api.Messages;

public class PaymentRequestedHandler(PaymentsDbContext db, IPaymentGateway gateway, TimeProvider clock)
    : IMessageHandler<PaymentRequested>
{
    public async Task HandleAsync(PaymentRequested request, CancellationToken ct)
    {
        // One order is paid once, so the order id is a good idempotency key.
        var result = await gateway.ChargeAsync(
            request.OrderId.ToString(), request.Amount, request.PaymentToken, ct);

        db.Payments.Add(new Payment
        {
            OrderId = request.OrderId,
            Amount = request.Amount,
            Status = result.Succeeded ? PaymentStatus.Succeeded : PaymentStatus.Failed,
            FailureReason = result.DeclineReason,
            GatewayReference = result.Reference,
            CreatedAt = clock.GetUtcNow()
        });

        if (result.Succeeded)
        {
            db.AddToOutbox(MessageTypes.PaymentSucceeded, new PaymentSucceeded(request.OrderId));
        }
        else
        {
            db.AddToOutbox(MessageTypes.PaymentFailed, new PaymentFailed(request.OrderId, result.DeclineReason!));
        }
    }
}
