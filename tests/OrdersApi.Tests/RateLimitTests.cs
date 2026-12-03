using System.Net;
using System.Net.Http.Json;

namespace OrdersApi.Tests;

public class StrictRateLimitFactory : ApiFactory
{
    protected override int AuthPermitLimit => 3;
}

public class RateLimitTests(StrictRateLimitFactory factory) : IClassFixture<StrictRateLimitFactory>
{
    [Fact]
    public async Task Login_TooManyAttempts_Returns429()
    {
        var client = factory.CreateClient();
        var wrong = new { email = "victim@example.com", password = "guess-guess" };

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++)
            statuses.Add((await client.PostAsJsonAsync("/auth/login", wrong)).StatusCode);

        Assert.All(statuses.Take(3), s => Assert.Equal(HttpStatusCode.Unauthorized, s));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[3]);
    }
}
