namespace OrdersApi.Api.Payments;

public interface IPaymentGateway
{
    Task<bool> ChargeAsync(Guid orderId, decimal amount, CancellationToken ct);
}

// Simula um gateway externo instável. Payments:FailureRate (0..1) controla a chance de falha por tentativa.
public class FakePaymentGateway(IConfiguration config) : IPaymentGateway
{
    public async Task<bool> ChargeAsync(Guid orderId, decimal amount, CancellationToken ct)
    {
        await Task.Delay(Random.Shared.Next(50, 200), ct);
        return Random.Shared.NextDouble() >= config.GetValue("Payments:FailureRate", 0.3);
    }
}
