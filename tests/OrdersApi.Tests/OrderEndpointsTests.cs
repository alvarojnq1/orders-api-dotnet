using System.Net;
using System.Net.Http.Json;

namespace OrdersApi.Tests;

public class OrderEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    private record Item(string Sku, int Quantity, decimal UnitPrice);
    private record OrderDto(Guid Id, string CustomerEmail, string Status, decimal Total, List<Item> Items);

    [Fact]
    public async Task Create_ThenGet_ReturnsOrderWithComputedTotal()
    {
        var create = await _client.PostAsJsonAsync("/orders", new
        {
            customerEmail = "ana@example.com",
            items = new[] { new Item("SKU-1", 2, 10.50m), new Item("SKU-2", 1, 5m) }
        });

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<OrderDto>();
        Assert.Equal(26.00m, created!.Total);
        Assert.Equal("Pending", created.Status);

        var fetched = await _client.GetFromJsonAsync<OrderDto>(create.Headers.Location);
        Assert.Equal(created.Id, fetched!.Id);
        Assert.Equal(2, fetched.Items.Count);
    }

    [Fact]
    public async Task Get_UnknownId_Returns404()
    {
        var response = await _client.GetAsync($"/orders/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("not-an-email", 1, 10)]
    [InlineData("ana@example.com", 0, 10)]
    [InlineData("ana@example.com", 1, 0)]
    public async Task Create_InvalidRequest_Returns400(string email, int qty, decimal price)
    {
        var response = await _client.PostAsJsonAsync("/orders", new
        {
            customerEmail = email,
            items = new[] { new Item("SKU-1", qty, price) }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithoutItems_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/orders",
            new { customerEmail = "ana@example.com", items = Array.Empty<Item>() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
