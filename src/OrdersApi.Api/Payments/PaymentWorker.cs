using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using OrdersApi.Api.Data;
using OrdersApi.Api.Orders;

namespace OrdersApi.Api.Payments;

public class PaymentWorker(
    PaymentQueue queue,
    IServiceScopeFactory scopes,
    IPaymentGateway gateway,
    HybridCache cache,
    ILogger<PaymentWorker> logger) : BackgroundService
{
    private const int MaxAttempts = 3;
    private readonly string _consumer = Environment.MachineName;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await queue.EnsureGroupAsync();

        // Primeiro reprocessa o que ficou sem ACK de uma execução anterior.
        var pendingOnly = true;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var messages = await queue.ReadAsync(_consumer, pendingOnly);
                if (messages.Count == 0)
                {
                    if (pendingOnly) { pendingOnly = false; continue; }
                    await Task.Delay(TimeSpan.FromMilliseconds(500), ct);
                    continue;
                }

                foreach (var message in messages)
                {
                    if (message.OrderId is { } id)
                        await ProcessAsync(id, message.TraceParent, ct);
                    else
                        logger.LogWarning("Discarding malformed payment message {MessageId}", message.MessageId);

                    await queue.AckAsync(message.MessageId);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                // Sem ACK: a mensagem fica pendente e é reprocessada na próxima volta.
                logger.LogError(e, "Payment worker loop failed; retrying");
                pendingOnly = true;
                await Task.Delay(TimeSpan.FromSeconds(2), ct);
            }
        }
    }

    private async Task ProcessAsync(Guid orderId, string? traceParent, CancellationToken ct)
    {
        // Continua o trace do POST /pay: no dashboard, request e processamento aparecem num trace só.
        ActivityContext.TryParse(traceParent, null, out var parent);
        using var activity = Telemetry.Source.StartActivity("ProcessPayment", ActivityKind.Consumer, parent);
        activity?.SetTag("order.id", orderId);

        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();

        var total = await db.Orders
            .Where(o => o.Id == orderId && o.Status == OrderStatus.PaymentProcessing)
            .Select(o => (decimal?)o.Total)
            .FirstOrDefaultAsync(ct);
        if (total is null)
            return; // Já processado (mensagem reentregue) ou pedido inexistente.

        var started = Stopwatch.GetTimestamp();
        var paid = false;
        for (var attempt = 1; attempt <= MaxAttempts && !paid; attempt++)
        {
            paid = await gateway.ChargeAsync(orderId, total.Value, ct);
            if (!paid && attempt < MaxAttempts)
                await Task.Delay(TimeSpan.FromMilliseconds(200 * attempt), ct);
        }

        var status = paid ? OrderStatus.Paid : OrderStatus.PaymentFailed;
        Telemetry.PaymentDuration.Record(Stopwatch.GetElapsedTime(started).TotalSeconds);
        Telemetry.PaymentsProcessed.Add(1, new KeyValuePair<string, object?>("status", status.ToString()));
        activity?.SetTag("payment.status", status.ToString());
        if (!paid) activity?.SetStatus(ActivityStatusCode.Error, "Gateway kept failing");
        await db.Orders
            .Where(o => o.Id == orderId && o.Status == OrderStatus.PaymentProcessing)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, status), ct);
        await cache.RemoveAsync(OrderCache.Key(orderId), ct);

        logger.LogInformation("Order {OrderId} payment finished: {Status}", orderId, status);
    }
}
