using Catalog.Api.Products;
using Microsoft.EntityFrameworkCore;
using Store.Messaging;

namespace Catalog.Api.Data;

public class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockReservation> StockReservations => Set<StockReservation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>(product =>
        {
            product.Property(p => p.Name).HasMaxLength(200);
            product.Property(p => p.Description).HasMaxLength(2000);
            product.Property(p => p.Price).HasPrecision(18, 2);

            // The last line of defence: even buggy code cannot store negative stock.
            product.ToTable(t => t.HasCheckConstraint("CK_Products_Stock", "Stock >= 0"));

            // Sample products, added by the first migration.
            product.HasData(
                new Product { Id = 1, Name = "Mechanical keyboard", Description = "Compact layout, brown switches", Price = 249.00m, Stock = 25 },
                new Product { Id = 2, Name = "Wireless mouse", Description = "Silent buttons, USB-C charging", Price = 119.00m, Stock = 40 },
                new Product { Id = 3, Name = "27-inch monitor", Description = "1440p IPS panel", Price = 899.00m, Stock = 8 });
        });

        modelBuilder.Entity<StockReservation>().HasKey(r => new { r.OrderId, r.ProductId });

        modelBuilder.AddMessagingTables();
    }
}
