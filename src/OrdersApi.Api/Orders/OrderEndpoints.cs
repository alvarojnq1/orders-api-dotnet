using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using OrdersApi.Api.Auth;
using OrdersApi.Api.Data;
using OrdersApi.Api.Payments;

namespace OrdersApi.Api.Orders;

public record CreateOrderItemRequest(
    [Required, MaxLength(64)] string Sku,
    [Range(1, 1000)] int Quantity,
    [Range(typeof(decimal), "0.01", "1000000", ParseLimitsInInvariantCulture = true)] decimal UnitPrice);

public record CreateOrderRequest([Required, MinLength(1)] List<CreateOrderItemRequest> Items);

public record OrderResponse(
    Guid Id, Guid CustomerId, string Status, decimal Total,
    DateTimeOffset CreatedAt, IReadOnlyList<OrderItem> Items)
{
    public static OrderResponse From(Order o) =>
        new(o.Id, o.CustomerId, o.Status.ToString(), o.Total, o.CreatedAt, o.Items);
}

public static class OrderCache
{
    public static string Key(Guid orderId) => $"order:{orderId}";
}

public static class OrderEndpoints
{
    public static void MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/orders").WithTags("Orders").RequireAuthorization();

        group.MapPost("/", async (CreateOrderRequest req, ClaimsPrincipal user, OrdersDbContext db) =>
        {
            var order = Order.Create(
                user.UserId(),
                req.Items.Select(i => new OrderItem(i.Sku, i.Quantity, i.UnitPrice)));
            db.Orders.Add(order);
            await db.SaveChangesAsync();
            Telemetry.OrdersCreated.Add(1);
            return Results.Created($"/orders/{order.Id}", OrderResponse.From(order));
        })
          .Produces(StatusCodes.Status401Unauthorized)
          .WithSummary("Create an order")
          .WithDescription("The total is computed on the server from the items; the owner comes from the token.")
          .Produces<OrderResponse>(StatusCodes.Status201Created)
          .ProducesValidationProblem();

        // Cache em duas camadas (memória local + Redis). O dono é checado DEPOIS do cache,
        // então o pedido de outra pessoa continua 404, não 403, e os ids não podem ser sondados.
        group.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal user, OrdersDbContext db, HybridCache cache, CancellationToken ct) =>
        {
            var order = await cache.GetOrCreateAsync(OrderCache.Key(id), async token =>
                await db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == id, token) is { } o
                    ? OrderResponse.From(o)
                    : null,
                cancellationToken: ct);

            if (order is null)
            {
                // Não guarda "não existe": ids aleatórios não podem encher o cache.
                await cache.RemoveAsync(OrderCache.Key(id), ct);
                return Results.NotFound();
            }
            return order.CustomerId == user.UserId() ? Results.Ok(order) : Results.NotFound();
        })
          .Produces(StatusCodes.Status401Unauthorized)
          .WithSummary("Get one of your orders")
          .WithDescription("Another customer's order returns 404, not 403, so order ids can't be probed.")
          .Produces<OrderResponse>()
          .Produces(StatusCodes.Status404NotFound);

        // Pending/PaymentFailed -> PaymentProcessing numa única UPDATE atômica:
        // dois cliques em "pagar" nunca geram duas cobranças.
        group.MapPost("/{id:guid}/pay", async (Guid id, ClaimsPrincipal user, OrdersDbContext db, PaymentQueue queue, HybridCache cache) =>
        {
            var userId = user.UserId();
            var updated = await db.Orders
                .Where(o => o.Id == id && o.CustomerId == userId
                            && (o.Status == OrderStatus.Pending || o.Status == OrderStatus.PaymentFailed))
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.PaymentProcessing));

            if (updated == 0)
                return await db.Orders.AnyAsync(o => o.Id == id && o.CustomerId == userId)
                    ? Results.Problem("Order is not awaiting payment.", statusCode: StatusCodes.Status409Conflict)
                    : Results.NotFound();

            // ponytail: se o Redis cair entre a UPDATE e o enqueue, o pedido fica preso em PaymentProcessing.
            // Upgrade: outbox pattern (gravar a mensagem na mesma transação e publicar depois).
            await cache.RemoveAsync(OrderCache.Key(id));
            await queue.EnqueueAsync(id);
            return Results.Accepted($"/orders/{id}");
        })
          .Produces(StatusCodes.Status401Unauthorized)
          .WithSummary("Request payment")
          .WithDescription("Queues the payment and returns 202 right away; poll GET /orders/{id} until the status is Paid or PaymentFailed. Only Pending or PaymentFailed orders can be paid, so a double click never charges twice.")
          .Produces(StatusCodes.Status202Accepted)
          .ProducesProblem(StatusCodes.Status409Conflict)
          .Produces(StatusCodes.Status404NotFound);

        group.MapGet("/", async (ClaimsPrincipal user, OrdersDbContext db, int page = 1, int pageSize = 20) =>
        {
            page = Math.Max(page, 1);
            pageSize = Math.Clamp(pageSize, 1, 100);
            var userId = user.UserId();
            var orders = await db.Orders.AsNoTracking()
                .Where(o => o.CustomerId == userId)
                .OrderByDescending(o => o.CreatedAt)
                .Skip((page - 1) * pageSize).Take(pageSize)
                .ToListAsync();
            return Results.Ok(orders.Select(OrderResponse.From));
        })
          .Produces(StatusCodes.Status401Unauthorized)
          .WithSummary("List your orders, newest first")
          .Produces<IEnumerable<OrderResponse>>();
    }
}
