namespace Payments.Api.Payments;

// The payment company. A real one (Stripe, Moyasar, HyperPay...) would be another class
// that implements this interface, and nothing else would change.
public interface IPaymentGateway
{
    // "Declined" is a normal answer and is returned. A gateway that cannot be reached
    // throws instead, so the message is tried again later.
    //
    // idempotencyKey: if we crash after charging but before saving, the same request is sent
    // again. Real gateways recognise the key and return the first result, not a second charge.
    Task<ChargeResult> ChargeAsync(
        string idempotencyKey, decimal amount, string paymentToken, CancellationToken ct);
}

public record ChargeResult(string? Reference, string? DeclineReason)
{
    public bool Succeeded => DeclineReason is null;
}

// Takes no real money. Only the token "tok_success" is accepted.
public class FakePaymentGateway : IPaymentGateway
{
    public const string SuccessToken = "tok_success";

    public Task<ChargeResult> ChargeAsync(
        string idempotencyKey, decimal amount, string paymentToken, CancellationToken ct) =>
        Task.FromResult(paymentToken == SuccessToken
            ? new ChargeResult($"fake_{idempotencyKey}", null)
            : new ChargeResult(null, "Card declined"));
}
