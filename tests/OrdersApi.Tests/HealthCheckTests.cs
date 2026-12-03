using System.Net;

namespace OrdersApi.Tests;

public class HealthCheckTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("/health")]       // liveness
    [InlineData("/health/ready")] // readiness: Postgres + Redis
    public async Task Health_ReturnsHealthy(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }
}
