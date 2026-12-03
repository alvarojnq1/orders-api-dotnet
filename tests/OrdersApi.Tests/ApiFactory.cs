using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace OrdersApi.Tests;

// Sobe Postgres e Redis reais em container uma vez por classe de teste.
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RedisContainer _redis = new RedisBuilder("redis:8-alpine").Build();

    // Testes de pagamento ajustam isso para forçar sucesso (0) ou falha (1).
    protected virtual double PaymentFailureRate => 0;

    // Alto por padrão: cada teste cadastra usuários. RateLimitTests baixa isso.
    protected virtual int AuthPermitLimit => 10_000;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Orders", _db.GetConnectionString());
        builder.UseSetting("ConnectionStrings:Redis", _redis.GetConnectionString());
        builder.UseSetting("Jwt:Key", "test-only-signing-key-0123456789abcdef-0123456789");
        builder.UseSetting("RateLimit:AuthPermitLimit", AuthPermitLimit.ToString());
        builder.UseSetting("Payments:FailureRate", PaymentFailureRate.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    public Task InitializeAsync() => Task.WhenAll(_db.StartAsync(), _redis.StartAsync());

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await Task.WhenAll(_db.DisposeAsync().AsTask(), _redis.DisposeAsync().AsTask());
    }

    // Cadastra um usuário novo e devolve um client já com o Bearer token.
    public async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var client = CreateClient();
        var credentials = new { email = $"{Guid.NewGuid()}@example.com", password = "Sup3r-secret" };

        (await client.PostAsJsonAsync("/auth/register", credentials)).EnsureSuccessStatusCode();
        var login = await client.PostAsJsonAsync("/auth/login", credentials);
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<TokenDto>())!.AccessToken;

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private record TokenDto(string AccessToken);
}
