using System.Net;
using System.Net.Http.Json;

namespace OrdersApi.Tests;

public class FailingGatewayFactory : ApiFactory
{
    protected override double PaymentFailureRate => 1;
}

file record OrderDto(Guid Id, string Status);

file static class PaymentFlow
{
    public static async Task<Uri> CreateOrderAsync(HttpClient client)
    {
        var create = await client.PostAsJsonAsync("/orders",
            new { items = new[] { new { sku = "SKU-1", quantity = 1, unitPrice = 10m } } });
        create.EnsureSuccessStatusCode();
        return create.Headers.Location!;
    }

    // O worker roda em background: espera o status sair de PaymentProcessing.
    public static async Task<string> WaitForFinalStatusAsync(HttpClient client, Uri order)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            var status = (await client.GetFromJsonAsync<OrderDto>(order))!.Status;
            if (status != "PaymentProcessing") return status;
            await Task.Delay(200);
        }
        throw new TimeoutException("Payment was not processed in time.");
    }
}

public class PaymentTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Pay_IsProcessedInBackground_AndOrderBecomesPaid()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var order = await PaymentFlow.CreateOrderAsync(client);

        var pay = await client.PostAsync($"{order}/pay", null);

        Assert.Equal(HttpStatusCode.Accepted, pay.StatusCode);
        Assert.Equal("Paid", await PaymentFlow.WaitForFinalStatusAsync(client, order));
    }

    [Fact]
    public async Task PayTwice_SecondCallIsRejected()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var order = await PaymentFlow.CreateOrderAsync(client);

        var first = await client.PostAsync($"{order}/pay", null);
        var second = await client.PostAsync($"{order}/pay", null);

        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Pay_SomeoneElsesOrder_Returns404()
    {
        var alice = await factory.CreateAuthenticatedClientAsync();
        var bob = await factory.CreateAuthenticatedClientAsync();
        var order = await PaymentFlow.CreateOrderAsync(alice);

        var pay = await bob.PostAsync($"{order}/pay", null);

        Assert.Equal(HttpStatusCode.NotFound, pay.StatusCode);
    }
}

public class FailingPaymentTests(FailingGatewayFactory factory) : IClassFixture<FailingGatewayFactory>
{
    [Fact]
    public async Task Pay_WhenGatewayKeepsFailing_OrderBecomesPaymentFailed_AndCanBeRetried()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var order = await PaymentFlow.CreateOrderAsync(client);

        await client.PostAsync($"{order}/pay", null);
        Assert.Equal("PaymentFailed", await PaymentFlow.WaitForFinalStatusAsync(client, order));

        var retry = await client.PostAsync($"{order}/pay", null);
        Assert.Equal(HttpStatusCode.Accepted, retry.StatusCode);
    }
}
