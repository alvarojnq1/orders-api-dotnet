using Microsoft.EntityFrameworkCore;
using OrdersApi.Api.Auth;
using OrdersApi.Api.Orders;

namespace OrdersApi.Api.Data;

public class OrdersDbContext(DbContextOptions<OrdersDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<User>(u =>
        {
            u.ToTable("users");
            u.Property(x => x.Email).HasMaxLength(254);
            u.HasIndex(x => x.Email).IsUnique();
        });

        model.Entity<Order>(o =>
        {
            o.ToTable("orders");
            o.HasOne<User>().WithMany().HasForeignKey(x => x.CustomerId);
            o.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            o.Property(x => x.Total).HasPrecision(12, 2);
            o.HasIndex(x => new { x.CustomerId, x.CreatedAt });
            o.OwnsMany(x => x.Items, i =>
            {
                i.ToTable("order_items");
                i.Property(x => x.Sku).HasMaxLength(64);
                i.Property(x => x.UnitPrice).HasPrecision(12, 2);
            });
        });
    }
}
