using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.EntityFrameworkCore;
using OrdersApi.Api;
using OrdersApi.Api.Auth;
using OrdersApi.Api.Data;
using OrdersApi.Api.Orders;
using OrdersApi.Api.Payments;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using StackExchange.Redis;

DotEnv.Load();

var builder = WebApplication.CreateBuilder(args);

var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOptions>()
    ?? throw new InvalidOperationException("Missing 'Jwt' configuration.");
if (string.IsNullOrEmpty(jwt.Key))
    throw new InvalidOperationException("Missing Jwt__Key. Copy .env.example to .env (local) or set the environment variable.");
if (jwt.SigningKey.KeySize < 256)
    throw new InvalidOperationException("Jwt:Key must be at least 32 bytes.");

builder.Services.AddOpenApi(OpenApiConfig.Configure);
builder.Services.AddValidation();
builder.Services.AddProblemDetails();
// "ready" = consegue atender de verdade (banco e Redis respondendo).
builder.Services.AddHealthChecks()
    .AddDbContextCheck<OrdersDbContext>("postgres", tags: ["ready"])
    .AddCheck<RedisHealthCheck>("redis", tags: ["ready"]);

// Traces, métricas e logs via OpenTelemetry. Só exporta se OTEL_EXPORTER_OTLP_ENDPOINT estiver definido
// (Aspire Dashboard no compose; na AWS, um collector como o ADOT).
var otel = builder.Services.AddOpenTelemetry()
    .ConfigureResource(r => r.AddService(Telemetry.ServiceName))
    .WithTracing(t => t
        .AddAspNetCoreInstrumentation(o => o.Filter = ctx => !ctx.Request.Path.StartsWithSegments("/health"))
        .AddSource("Npgsql", Telemetry.ServiceName))
    .WithMetrics(m => m
        .AddAspNetCoreInstrumentation()
        .AddMeter("System.Runtime", "Npgsql", Telemetry.ServiceName))
    .WithLogging();
if (!string.IsNullOrEmpty(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
    otel.UseOtlpExporter();
builder.Services.AddDbContext<OrdersDbContext>(o =>
    o.UseNpgsql(RequiredConnectionString("Orders")));

builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
    ConnectionMultiplexer.Connect(RequiredConnectionString("Redis")));
builder.Services.AddStackExchangeRedisCache(o =>
    o.Configuration = RequiredConnectionString("Redis"));
builder.Services.AddHybridCache(o => o.DefaultEntryOptions = new HybridCacheEntryOptions
{
    Expiration = TimeSpan.FromMinutes(5),
    // ponytail: a remoção invalida o Redis e a memória DESTA instância; outras instâncias
    // podem servir um status velho por até 5s. Upgrade: pub/sub de invalidação se isso importar.
    LocalCacheExpiration = TimeSpan.FromSeconds(5),
});
builder.Services.AddSingleton<PaymentQueue>();
builder.Services.AddSingleton<IPaymentGateway, FakePaymentGateway>();
builder.Services.AddHostedService<PaymentWorker>();

builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false; // keep "sub" as-is
        o.TokenValidationParameters = new()
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = jwt.SigningKey,
        };
    });
builder.Services.AddAuthorization();

// Contra força bruta em login/cadastro: N requisições por minuto por IP.
// Atrás do ALB o IP real vem do X-Forwarded-For (ASPNETCORE_FORWARDEDHEADERS_ENABLED na task do ECS).
var authPermitLimit = builder.Configuration.GetValue("RateLimit:AuthPermitLimit", 10);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(AuthRateLimit.Policy, ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = authPermitLimit, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

// Docs ligadas em dev e onde OpenApi__Enabled=true (compose); desligadas por padrão em produção.
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("OpenApi:Enabled"))
{
    app.MapOpenApi();
    app.UseSwaggerUI(o =>
    {
        o.SwaggerEndpoint("/openapi/v1.json", "Orders API v1");
        o.EnablePersistAuthorization(); // mantém o token ao recarregar a página
    });
}

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<OrdersDbContext>().Database.Migrate();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// Liveness: o processo está de pé (usado pelo ALB; não depende de banco para não derrubar tudo junto).
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });
// Readiness: dependências respondendo. Útil para diagnóstico e para orquestradores que separam os dois.
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") });
app.MapAuthEndpoints();
app.MapOrderEndpoints();

app.Run();

string RequiredConnectionString(string name) =>
    builder.Configuration.GetConnectionString(name) is { Length: > 0 } value
        ? value
        : throw new InvalidOperationException(
            $"Missing ConnectionStrings__{name}. Copy .env.example to .env (local) or set the environment variable.");
