using System.Net;
using System.Net.Http;
using System.Text.Json.Nodes;
using ClaudeUsageWidget.Usage;

namespace ClaudeUsageWidget.Tests;

public class TokenRefresherTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeMilliseconds(1_800_000_000_000);

    private class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Calls;
        public string? Body;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c)
        {
            Calls++;
            Body = r.Content is null ? null : await r.Content.ReadAsStringAsync(c);
            return respond(r);
        }
    }

    private static HttpResponseMessage Ok() => new(HttpStatusCode.OK)
    {
        Content = new StringContent("{\"access_token\":\"new-access\",\"refresh_token\":\"r2\",\"expires_in\":3600,\"refresh_token_expires_in\":86400}"),
    };

    private static string Creds(long expiresAt, string refresh = "r1") =>
        "{\"claudeAiOauth\":{\"accessToken\":\"old\",\"refreshToken\":\"" + refresh + "\",\"expiresAt\":" + expiresAt +
        ",\"scopes\":[\"user:inference\",\"user:profile\"],\"refreshTokenExpiresAt\":" + (Now.ToUnixTimeMilliseconds() + 999_999_999) +
        "},\"mcpOAuth\":{\"keep\":1}}";

    private static string TempFile(string content)
    {
        var p = Path.Combine(Path.GetTempPath(), "cuw-tok-" + Guid.NewGuid() + ".json");
        File.WriteAllText(p, content);
        return p;
    }

    [Fact]
    public async Task Expired_token_is_renewed_and_written_back_keeping_the_rest()
    {
        var p = TempFile(Creds(Now.ToUnixTimeMilliseconds() - 1000));
        var h = new Handler(_ => Ok());
        Assert.True(await TokenRefresher.RefreshIfExpiredAsync(new HttpClient(h), p, Now));

        var o = JsonNode.Parse(File.ReadAllText(p))!;
        Assert.Equal("new-access", (string?)o["claudeAiOauth"]!["accessToken"]);
        Assert.Equal("r2", (string?)o["claudeAiOauth"]!["refreshToken"]);
        Assert.Equal(Now.ToUnixTimeMilliseconds() + 3_600_000, (long)o["claudeAiOauth"]!["expiresAt"]!);
        Assert.Equal(1, (int)o["mcpOAuth"]!["keep"]!);
        Assert.Contains("\"grant_type\":\"refresh_token\"", h.Body);
        Assert.Contains("\"scope\":\"user:inference user:profile\"", h.Body);
    }

    [Fact]
    public async Task Valid_token_is_left_alone_without_any_request()
    {
        var p = TempFile(Creds(Now.ToUnixTimeMilliseconds() + 3_600_000));
        var h = new Handler(_ => Ok());
        Assert.False(await TokenRefresher.RefreshIfExpiredAsync(new HttpClient(h), p, Now));
        Assert.Equal(0, h.Calls);
    }

    [Fact]
    public async Task Failed_request_leaves_the_file_untouched()
    {
        var original = Creds(Now.ToUnixTimeMilliseconds() - 1000);
        var p = TempFile(original);
        var h = new Handler(_ => new HttpResponseMessage(HttpStatusCode.BadRequest));
        Assert.False(await TokenRefresher.RefreshIfExpiredAsync(new HttpClient(h), p, Now));
        Assert.Equal(original, File.ReadAllText(p));
    }

    [Fact]
    public async Task File_changed_by_Claude_Code_during_the_request_is_not_overwritten()
    {
        var p = TempFile(Creds(Now.ToUnixTimeMilliseconds() - 1000));
        var theirs = Creds(Now.ToUnixTimeMilliseconds() + 5_000_000, "r-from-claude-code");
        var h = new Handler(_ => { File.WriteAllText(p, theirs); return Ok(); });
        Assert.False(await TokenRefresher.RefreshIfExpiredAsync(new HttpClient(h), p, Now));
        Assert.Equal(theirs, File.ReadAllText(p));
    }

    [Fact]
    public async Task Missing_or_broken_file_is_ignored()
    {
        var h = new Handler(_ => Ok());
        Assert.False(await TokenRefresher.RefreshIfExpiredAsync(new HttpClient(h), Path.Combine(Path.GetTempPath(), "nope-" + Guid.NewGuid()), Now));
        Assert.False(await TokenRefresher.RefreshIfExpiredAsync(new HttpClient(h), TempFile("{ nope"), Now));
        Assert.Equal(0, h.Calls);
    }
}
