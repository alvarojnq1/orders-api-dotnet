using Microsoft.EntityFrameworkCore;
using OrdersApi.Api.Orders;

namespace OrdersApi.Api.Data;

public class OrdersDbContext(DbContextOptions<OrdersDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Order>(o =>
        {
            o.ToTable("orders");
            o.Property(x => x.CustomerEmail).HasMaxLength(254);
            o.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            o.Property(x => x.Total).HasPrecision(12, 2);
            o.HasIndex(x => x.CreatedAt);
            o.OwnsMany(x => x.Items, i =>
            {
                i.ToTable("order_items");
                i.Property(x => x.Sku).HasMaxLength(64);
                i.Property(x => x.UnitPrice).HasPrecision(12, 2);
            });
        });
    }
}
