using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.EntityFrameworkCore;
using OrdersApi.Api;
using OrdersApi.Api.Auth;
using OrdersApi.Api.Data;
using OrdersApi.Api.Orders;
using OrdersApi.Api.Payments;
using StackExchange.Redis;

DotEnv.Load();

var builder = WebApplication.CreateBuilder(args);

var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOptions>()
    ?? throw new InvalidOperationException("Missing 'Jwt' configuration.");
if (string.IsNullOrEmpty(jwt.Key))
    throw new InvalidOperationException("Missing Jwt__Key. Copy .env.example to .env (local) or set the environment variable.");
if (jwt.SigningKey.KeySize < 256)
    throw new InvalidOperationException("Jwt:Key must be at least 32 bytes.");

builder.Services.AddOpenApi();
builder.Services.AddValidation();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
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
// ponytail: atrás de load balancer o IP visto é o do LB; ativar ForwardedHeaders no deploy (etapa 8).
var authPermitLimit = builder.Configuration.GetValue("RateLimit:AuthPermitLimit", 10);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(AuthRateLimit.Policy, ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = authPermitLimit, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<OrdersDbContext>().Database.Migrate();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapHealthChecks("/health");
app.MapAuthEndpoints();
app.MapOrderEndpoints();

app.Run();

string RequiredConnectionString(string name) =>
    builder.Configuration.GetConnectionString(name) is { Length: > 0 } value
        ? value
        : throw new InvalidOperationException(
            $"Missing ConnectionStrings__{name}. Copy .env.example to .env (local) or set the environment variable.");
