using Microsoft.EntityFrameworkCore;
using Orders.Api.Orders;
using Store.Messaging;

namespace Orders.Api.Data;

public class OrdersDbContext(DbContextOptions<OrdersDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Order>(order =>
        {
            order.Property(o => o.Id).ValueGeneratedNever();
            order.Property(o => o.CustomerEmail).HasMaxLength(256);
            order.Property(o => o.Total).HasPrecision(18, 2);

            order.Property(o => o.PaymentToken).HasMaxLength(200);
            order.Property(o => o.CancelReason).HasMaxLength(500);

            // Stored as text ("Pending"), which is easier to read in the database than 0, 1, 2.
            order.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);

            order.HasIndex(o => new { o.CustomerId, o.CreatedAt }); // for "my orders"

            order.HasMany(o => o.Items).WithOne().HasForeignKey("OrderId").IsRequired();
        });

        modelBuilder.Entity<OrderItem>(item =>
        {
            item.ToTable("OrderItems");
            item.Property(i => i.ProductName).HasMaxLength(200);
            item.Property(i => i.UnitPrice).HasPrecision(18, 2);
        });

        modelBuilder.AddMessagingTables();
    }
}
