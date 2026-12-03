using System.Net;
using System.Net.Http.Json;

namespace OrdersApi.Tests;

public class OrderEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private record Item(string Sku, int Quantity, decimal UnitPrice);
    private record OrderDto(Guid Id, Guid CustomerId, string Status, decimal Total, List<Item> Items);

    private static object NewOrder(params Item[] items) => new { items };

    [Fact]
    public async Task Create_ThenGet_ReturnsOrderWithComputedTotal()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var create = await client.PostAsJsonAsync("/orders",
            NewOrder(new Item("SKU-1", 2, 10.50m), new Item("SKU-2", 1, 5m)));

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<OrderDto>();
        Assert.Equal(26.00m, created!.Total);
        Assert.Equal("Pending", created.Status);

        var fetched = await client.GetFromJsonAsync<OrderDto>(create.Headers.Location);
        Assert.Equal(created.Id, fetched!.Id);
        Assert.Equal(2, fetched.Items.Count);
    }

    [Fact]
    public async Task CachedOrder_IsInvalidated_WhenPaymentIsRequested()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var create = await client.PostAsJsonAsync("/orders", NewOrder(new Item("SKU-1", 1, 10m)));
        var url = create.Headers.Location;

        var before = await client.GetFromJsonAsync<OrderDto>(url); // popula o cache
        await client.PostAsync($"{url}/pay", null);
        var after = await client.GetFromJsonAsync<OrderDto>(url);

        Assert.Equal("Pending", before!.Status);
        Assert.NotEqual("Pending", after!.Status);
    }

    [Fact]
    public async Task WithoutToken_Returns401()
    {
        var response = await factory.CreateClient().GetAsync("/orders");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task OtherUsersOrder_IsInvisible()
    {
        var alice = await factory.CreateAuthenticatedClientAsync();
        var bob = await factory.CreateAuthenticatedClientAsync();
        var create = await alice.PostAsJsonAsync("/orders", NewOrder(new Item("SKU-1", 1, 10m)));

        var byId = await bob.GetAsync(create.Headers.Location);
        var list = await bob.GetFromJsonAsync<List<OrderDto>>("/orders");

        Assert.Equal(HttpStatusCode.NotFound, byId.StatusCode);
        Assert.Empty(list!);
    }

    [Fact]
    public async Task Get_UnknownId_Returns404()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync($"/orders/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 0)]
    public async Task Create_InvalidItem_Returns400(int qty, decimal price)
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/orders", NewOrder(new Item("SKU-1", qty, price)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithoutItems_Returns400()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/orders", NewOrder());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
