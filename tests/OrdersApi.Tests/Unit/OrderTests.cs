using OrdersApi.Api.Orders;

namespace OrdersApi.Tests.Unit;

// Testes unitários: regra de negócio pura, sem banco nem HTTP.
public class OrderTests
{
    [Fact]
    public void Create_ComputesTotalFromItems()
    {
        var order = Order.Create(Guid.NewGuid(),
        [
            new OrderItem("SKU-1", 3, 19.90m),
            new OrderItem("SKU-2", 1, 0.30m),
        ]);

        Assert.Equal(60.00m, order.Total); // decimal: sem erro de arredondamento de double
    }

    [Fact]
    public void Create_StartsPendingAndOwnedByCustomer()
    {
        var customerId = Guid.NewGuid();

        var order = Order.Create(customerId, [new OrderItem("SKU-1", 1, 10m)]);

        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(customerId, order.CustomerId);
        Assert.NotEqual(Guid.Empty, order.Id);
    }

    [Fact]
    public void Create_GeneratesTimeOrderedIds()
    {
        // Guid v7: ids crescem com o tempo, o que mantém o índice da PK do Postgres compacto.
        var first = Order.Create(Guid.NewGuid(), [new OrderItem("A", 1, 1m)]);
        Thread.Sleep(2);
        var second = Order.Create(Guid.NewGuid(), [new OrderItem("A", 1, 1m)]);

        Assert.True(second.Id.CompareTo(first.Id) > 0);
    }
}
