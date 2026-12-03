using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using OrdersApi.Api.Data;

namespace OrdersApi.Api.Orders;

public record CreateOrderItemRequest(
    [Required, MaxLength(64)] string Sku,
    [Range(1, 1000)] int Quantity,
    [Range(typeof(decimal), "0.01", "1000000", ParseLimitsInInvariantCulture = true)] decimal UnitPrice);

public record CreateOrderRequest(
    [Required, EmailAddress, MaxLength(254)] string CustomerEmail,
    [Required, MinLength(1)] List<CreateOrderItemRequest> Items);

public record OrderResponse(
    Guid Id, string CustomerEmail, string Status, decimal Total,
    DateTimeOffset CreatedAt, IReadOnlyList<OrderItem> Items)
{
    public static OrderResponse From(Order o) =>
        new(o.Id, o.CustomerEmail, o.Status.ToString(), o.Total, o.CreatedAt, o.Items);
}

public static class OrderEndpoints
{
    public static void MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/orders").WithTags("Orders");

        group.MapPost("/", async (CreateOrderRequest req, OrdersDbContext db) =>
        {
            var order = Order.Create(
                req.CustomerEmail,
                req.Items.Select(i => new OrderItem(i.Sku, i.Quantity, i.UnitPrice)));
            db.Orders.Add(order);
            await db.SaveChangesAsync();
            return Results.Created($"/orders/{order.Id}", OrderResponse.From(order));
        });

        group.MapGet("/{id:guid}", async (Guid id, OrdersDbContext db) =>
            await db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == id) is { } order
                ? Results.Ok(OrderResponse.From(order))
                : Results.NotFound());

        group.MapGet("/", async (OrdersDbContext db, int page = 1, int pageSize = 20) =>
        {
            page = Math.Max(page, 1);
            pageSize = Math.Clamp(pageSize, 1, 100);
            var orders = await db.Orders.AsNoTracking()
                .OrderByDescending(o => o.CreatedAt)
                .Skip((page - 1) * pageSize).Take(pageSize)
                .ToListAsync();
            return Results.Ok(orders.Select(OrderResponse.From));
        });
    }
}
