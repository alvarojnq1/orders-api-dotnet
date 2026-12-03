using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http.Json;

namespace OrdersApi.Tests;

public class TracingTests(ApiFactory factory) : IClassFixture<ApiFactory>, IDisposable
{
    private readonly ConcurrentBag<Activity> _spans = [];
    private ActivityListener? _listener;

    [Fact]
    public async Task PaymentProcessing_ContinuesTheTraceOfThePayRequest()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = s => s.Name == "orders-api",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = _spans.Add,
        };
        ActivitySource.AddActivityListener(_listener);

        var client = await factory.CreateAuthenticatedClientAsync();
        var create = await client.PostAsJsonAsync("/orders",
            new { items = new[] { new { sku = "SKU-1", quantity = 1, unitPrice = 10m } } });
        var orderId = (await create.Content.ReadFromJsonAsync<IdDto>())!.Id;

        // Trace id conhecido, como se viesse de um cliente/gateway instrumentado.
        var traceId = ActivityTraceId.CreateRandom();
        var pay = new HttpRequestMessage(HttpMethod.Post, $"/orders/{orderId}/pay");
        pay.Headers.Add("traceparent", $"00-{traceId}-{ActivitySpanId.CreateRandom()}-01");
        await client.SendAsync(pay);

        var deadline = DateTime.UtcNow.AddSeconds(15);
        Activity? span = null;
        while (span is null && DateTime.UtcNow < deadline)
        {
            span = _spans.FirstOrDefault(a => a.OperationName == "ProcessPayment"
                                              && Equals(a.GetTagItem("order.id"), orderId));
            await Task.Delay(100);
        }

        Assert.NotNull(span);
        Assert.Equal(traceId, span.TraceId);
        Assert.Equal("Paid", span.GetTagItem("payment.status"));
    }

    public void Dispose() => _listener?.Dispose();

    private record IdDto(Guid Id);
}
