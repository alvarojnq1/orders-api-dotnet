namespace OrdersApi.Api.Orders;

public enum OrderStatus { Pending, Paid, Cancelled }

public class Order
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public string CustomerEmail { get; private set; } = "";
    public OrderStatus Status { get; private set; } = OrderStatus.Pending;
    public decimal Total { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;
    public List<OrderItem> Items { get; private set; } = [];

    private Order() { } // EF

    public static Order Create(string customerEmail, IEnumerable<OrderItem> items)
    {
        var order = new Order { CustomerEmail = customerEmail, Items = items.ToList() };
        order.Total = order.Items.Sum(i => i.UnitPrice * i.Quantity);
        return order;
    }
}

public record OrderItem(string Sku, int Quantity, decimal UnitPrice);
