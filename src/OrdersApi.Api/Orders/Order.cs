namespace OrdersApi.Api.Orders;

public enum OrderStatus { Pending, PaymentProcessing, Paid, PaymentFailed, Cancelled }

public class Order
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid CustomerId { get; private set; }
    public OrderStatus Status { get; private set; } = OrderStatus.Pending;
    public decimal Total { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;
    public List<OrderItem> Items { get; private set; } = [];

    private Order() { } // EF

    public static Order Create(Guid customerId, IEnumerable<OrderItem> items)
    {
        var order = new Order { CustomerId = customerId, Items = items.ToList() };
        order.Total = order.Items.Sum(i => i.UnitPrice * i.Quantity);
        return order;
    }
}

public record OrderItem(string Sku, int Quantity, decimal UnitPrice);
