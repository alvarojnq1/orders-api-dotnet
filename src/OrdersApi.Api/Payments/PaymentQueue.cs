using StackExchange.Redis;

namespace OrdersApi.Api.Payments;

// Fila de pagamentos sobre Redis Streams: entrega at-least-once via consumer group.
public class PaymentQueue(IConnectionMultiplexer redis)
{
    public const string Stream = "payments";
    public const string Group = "payment-workers";
    private const string OrderIdField = "orderId";

    private IDatabase Db => redis.GetDatabase();

    public Task EnqueueAsync(Guid orderId) =>
        Db.StreamAddAsync(Stream, OrderIdField, orderId.ToString());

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
    public async Task<IReadOnlyList<(RedisValue MessageId, Guid? OrderId)>> ReadAsync(string consumer, bool pendingOnly, int count = 10)
    {
        var entries = await Db.StreamReadGroupAsync(Stream, Group, consumer,
            pendingOnly ? "0" : StreamPosition.NewMessages, count);
        return entries
            .Select(e => (e.Id, Guid.TryParse((string?)e[OrderIdField], out var id) ? id : (Guid?)null))
            .ToList();
    }

    public Task AckAsync(RedisValue messageId) => Db.StreamAcknowledgeAsync(Stream, Group, messageId);
}
