using System.Net;
using System.Text.Json;

namespace Athena.IntegrationTests;

/// <summary>Fixture with a very low limit, so that the limiting takes effect quickly.</summary>
public sealed class LowRateLimitFixture : ApiFixture
{
    protected override string AuthRateLimit => "3";
}

public class RateLimitTests(LowRateLimitFixture fixture) : IClassFixture<LowRateLimitFixture>
{
    [DatabaseFact]
    public async Task Auth_endpoints_answer_429_with_a_problem_code_when_the_limit_is_exceeded()
    {
        HttpResponseMessage? last = null;
        for (var i = 0; i < 6; i++)
        {
            last = await fixture.Client.PostAsync("/api/auth/login", new { email = "a@example.com", password = "x" });
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, last!.StatusCode);
        using var body = JsonDocument.Parse(await last.Content.ReadAsStringAsync());
        Assert.Equal("rate_limited", body.RootElement.GetProperty("code").GetString());
    }

    [DatabaseFact]
    public async Task The_csrf_endpoint_is_not_rate_limited()
    {
        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await fixture.Client.GetAsync("/api/auth/csrf")).StatusCode);
        }
    }
}
