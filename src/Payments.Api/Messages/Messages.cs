namespace Payments.Api.Messages;

// Orders has its own copy of these records. What the services share is the JSON, not the code.
public static class MessageTypes
{
    public const string PaymentRequested = "payment.requested";
    public const string PaymentSucceeded = "payment.succeeded";
    public const string PaymentFailed = "payment.failed";
}

public record PaymentRequested(Guid OrderId, decimal Amount, string PaymentToken);
public record PaymentSucceeded(Guid OrderId);
public record PaymentFailed(Guid OrderId, string Reason);
