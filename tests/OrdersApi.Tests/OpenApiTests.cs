using System.Net;
using System.Text.Json;

namespace OrdersApi.Tests;

public class OpenApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private async Task<JsonElement> GetSpecAsync()
    {
        var json = await factory.CreateClient().GetStringAsync("/openapi/v1.json");
        return JsonDocument.Parse(json).RootElement;
    }

    [Fact]
    public async Task Spec_DeclaresBearerScheme()
    {
        var spec = await GetSpecAsync();

        var scheme = spec.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        Assert.Equal("http", scheme.GetProperty("type").GetString());
        Assert.Equal("bearer", scheme.GetProperty("scheme").GetString());
    }

    [Fact]
    public async Task Spec_LocksOnlyProtectedEndpoints()
    {
        var paths = (await GetSpecAsync()).GetProperty("paths");

        Assert.True(paths.GetProperty("/orders").GetProperty("post").TryGetProperty("security", out _));
        Assert.False(paths.GetProperty("/auth/login").GetProperty("post").TryGetProperty("security", out _));
    }

    [Fact]
    public async Task Spec_DocumentsErrorResponses()
    {
        var pay = (await GetSpecAsync()).GetProperty("paths")
            .GetProperty("/orders/{id}/pay").GetProperty("post").GetProperty("responses");

        foreach (var status in new[] { "202", "401", "404", "409" })
            Assert.True(pay.TryGetProperty(status, out _), $"missing {status}");
    }

    [Fact]
    public async Task SwaggerUi_IsServed()
    {
        var response = await factory.CreateClient().GetAsync("/swagger/index.html");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
