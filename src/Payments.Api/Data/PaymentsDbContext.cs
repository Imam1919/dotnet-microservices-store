using Microsoft.EntityFrameworkCore;
using Payments.Api.Payments;
using Store.Messaging;

namespace Payments.Api.Data;

public class PaymentsDbContext(DbContextOptions<PaymentsDbContext> options) : DbContext(options)
{
    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Payment>(payment =>
        {
            payment.Property(p => p.Id).ValueGeneratedNever();
            payment.Property(p => p.Amount).HasPrecision(18, 2);
            payment.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
            payment.Property(p => p.FailureReason).HasMaxLength(400);
            payment.Property(p => p.GatewayReference).HasMaxLength(100);

            // The database refuses a second payment for the same order.
            payment.HasIndex(p => p.OrderId).IsUnique();
        });

        modelBuilder.AddMessagingTables();
    }
}
