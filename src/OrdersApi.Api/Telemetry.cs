using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace OrdersApi.Api;

// Spans e métricas próprios da aplicação (o resto vem da instrumentação do ASP.NET Core e do Npgsql).
public static class Telemetry
{
    public const string ServiceName = "orders-api";

    public static readonly ActivitySource Source = new(ServiceName);
    private static readonly Meter Meter = new(ServiceName);

    public static readonly Counter<long> OrdersCreated =
        Meter.CreateCounter<long>("orders.created", description: "Orders created");

    public static readonly Counter<long> PaymentsProcessed =
        Meter.CreateCounter<long>("payments.processed", description: "Payments finished, tagged by status");

    public static readonly Histogram<double> PaymentDuration =
        Meter.CreateHistogram<double>("payments.duration", unit: "s", description: "Time to charge, including retries");
}
