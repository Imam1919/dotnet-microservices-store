using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Payments.Api.Data;
using Store.Web;

namespace Payments.Api.Payments;

public record PaymentResponse(
    Guid OrderId, decimal Amount, PaymentStatus Status, string? FailureReason, DateTimeOffset CreatedAt);

public static class PaymentEndpoints
{
    // Read only. Payments are started by a message from Orders, never by a public request.
    public static void MapPaymentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/payments/{orderId:guid}", GetByOrder)
            .WithTags("Payments")
            .RequireAuthorization(StoreTokens.AdminPolicy);
    }

    private static async Task<Results<Ok<PaymentResponse>, NotFound>> GetByOrder(
        Guid orderId, PaymentsDbContext db, CancellationToken ct)
    {
        var payment = await db.Payments
            .Where(p => p.OrderId == orderId)
            .Select(p => new PaymentResponse(p.OrderId, p.Amount, p.Status, p.FailureReason, p.CreatedAt))
            .FirstOrDefaultAsync(ct);

        return payment is null ? TypedResults.NotFound() : TypedResults.Ok(payment);
    }
}
