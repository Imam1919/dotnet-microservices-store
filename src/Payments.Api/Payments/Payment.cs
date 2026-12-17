namespace Payments.Api.Payments;

public enum PaymentStatus
{
    Succeeded,
    Failed
}

public class Payment
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid OrderId { get; init; }
    public required decimal Amount { get; init; }
    public required PaymentStatus Status { get; init; }
    public string? FailureReason { get; init; }
    public string? GatewayReference { get; init; } // the payment company's own id, useful for refunds
    public required DateTimeOffset CreatedAt { get; init; }
}
