using System.Diagnostics;
using StackExchange.Redis;

namespace OrdersApi.Api.Payments;

// Fila de pagamentos sobre Redis Streams: entrega at-least-once via consumer group.
public class PaymentQueue(IConnectionMultiplexer redis)
{
    public const string Stream = "payments";
    public const string Group = "payment-workers";
    private const string OrderIdField = "orderId";
    private const string TraceParentField = "traceparent"; // W3C trace context: liga o span do worker ao request

    private IDatabase Db => redis.GetDatabase();

    public Task EnqueueAsync(Guid orderId) =>
        Db.StreamAddAsync(Stream,
        [
            new NameValueEntry(OrderIdField, orderId.ToString()),
            new NameValueEntry(TraceParentField, Activity.Current?.Id ?? ""),
        ]);

    public async Task EnsureGroupAsync()
    {
        try
        {
            await Db.StreamCreateConsumerGroupAsync(Stream, Group, StreamPosition.Beginning, createStream: true);
        }
        catch (RedisServerException e) when (e.Message.StartsWith("BUSYGROUP"))
        {
            // Grupo já existe.
        }
    }

    // ">" = mensagens novas; "0" = mensagens já entregues a este consumer e ainda sem ACK (ex.: após crash).
    public async Task<IReadOnlyList<PaymentMessage>> ReadAsync(string consumer, bool pendingOnly, int count = 10)
    {
        var entries = await Db.StreamReadGroupAsync(Stream, Group, consumer,
            pendingOnly ? "0" : StreamPosition.NewMessages, count);
        return entries
            .Select(e => new PaymentMessage(
                e.Id,
                Guid.TryParse((string?)e[OrderIdField], out var id) ? id : null,
                (string?)e[TraceParentField]))
            .ToList();
    }

    public Task AckAsync(RedisValue messageId) => Db.StreamAcknowledgeAsync(Stream, Group, messageId);
}

public record PaymentMessage(RedisValue MessageId, Guid? OrderId, string? TraceParent);
