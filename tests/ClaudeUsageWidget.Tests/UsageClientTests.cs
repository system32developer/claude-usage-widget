using System.Net;
using System.Net.Http;
using ClaudeUsageWidget.Usage;

namespace ClaudeUsageWidget.Tests;

public class UsageClientTests
{
    private class Fake(HttpStatusCode code, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c) =>
            Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(body) });
    }

    private static UsageClient Client(HttpStatusCode code, string body) => new(new HttpClient(new Fake(code, body)));
    private static string Fixture => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "usage.json"));

    [Fact]
    public async Task Parses_session_and_weekly_percent()
    {
        var s = await Client(HttpStatusCode.OK, Fixture).GetAsync("t");
        Assert.Equal(18.4, s.SessionPercent);
        Assert.Equal(2.5, s.WeeklyPercent);
        Assert.NotNull(s.SessionResetsAt);
    }

    [Fact]
    public async Task Null_weekly_when_field_missing()
    {
        var s = await Client(HttpStatusCode.OK, "{\"five_hour\":{\"utilization\":5}}").GetAsync("t");
        Assert.Equal(5, s.SessionPercent);
        Assert.Null(s.WeeklyPercent);
    }

    [Fact]
    public async Task Clamps_over_100()
    {
        var s = await Client(HttpStatusCode.OK, "{\"five_hour\":{\"utilization\":130}}").GetAsync("t");
        Assert.Equal(100, s.SessionPercent);
    }

    [Fact]
    public async Task Throws_auth_on_401() =>
        await Assert.ThrowsAsync<UsageAuthException>(() => Client(HttpStatusCode.Unauthorized, "{}").GetAsync("t"));

    [Fact]
    public void ReadAccessToken_returns_null_when_file_missing() =>
        Assert.Null(CredentialsReader.ReadAccessToken(Path.Combine(Path.GetTempPath(), "nope-" + Guid.NewGuid())));

    [Fact]
    public void ReadAccessToken_returns_null_on_invalid_json()
    {
        var p = Path.GetTempFileName();
        File.WriteAllText(p, "{ not json");
        Assert.Null(CredentialsReader.ReadAccessToken(p));
    }

    [Fact]
    public void ReadAccessToken_reads_token()
    {
        var p = Path.GetTempFileName();
        File.WriteAllText(p, "{\"claudeAiOauth\":{\"accessToken\":\"abc\"}}");
        Assert.Equal("abc", CredentialsReader.ReadAccessToken(p));
    }
    [Fact]
    public async Task Throws_rate_limit_with_retry_after_on_429()
    {
        var handler = new Fake((HttpStatusCode)429, "{}");
        var ex = await Assert.ThrowsAsync<UsageRateLimitException>(() => new UsageClient(new HttpClient(handler)).GetAsync("t"));
        Assert.Equal(TimeSpan.FromSeconds(60), ex.RetryAfter);
    }

}
