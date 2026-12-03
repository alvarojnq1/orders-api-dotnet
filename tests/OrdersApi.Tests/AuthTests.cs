using System.Net;
using System.Net.Http.Json;

namespace OrdersApi.Tests;

public class AuthTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    private static object Credentials(string email, string password = "Sup3r-secret") => new { email, password };

    [Fact]
    public async Task Register_ThenLogin_ReturnsToken()
    {
        var email = $"{Guid.NewGuid()}@example.com";

        var register = await _client.PostAsJsonAsync("/auth/register", Credentials(email));
        var login = await _client.PostAsJsonAsync("/auth/login", Credentials(email.ToUpperInvariant()));

        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Contains("accessToken", await login.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Register_DuplicateEmail_Returns409()
    {
        var email = $"{Guid.NewGuid()}@example.com";
        await _client.PostAsJsonAsync("/auth/register", Credentials(email));

        var again = await _client.PostAsJsonAsync("/auth/register", Credentials(email));

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Register_ShortPassword_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/auth/register", Credentials("a@example.com", "short"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("wrong-password")]
    [InlineData(null)] // email que não existe
    public async Task Login_BadCredentials_Returns401(string? password)
    {
        var email = $"{Guid.NewGuid()}@example.com";
        if (password is not null)
            await _client.PostAsJsonAsync("/auth/register", Credentials(email));

        var login = await _client.PostAsJsonAsync("/auth/login", Credentials(email, password ?? "Sup3r-secret"));

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }
}
