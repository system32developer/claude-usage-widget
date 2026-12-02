using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace ClaudeUsageWidget.Usage;

public class UsageClient(HttpClient http)
{
    private const string Url = "https://api.anthropic.com/api/oauth/usage";

    public async Task<UsageSnapshot> GetAsync(string token, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, Url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        req.Headers.Add("anthropic-beta", "oauth-2025-04-20");
        using var res = await http.SendAsync(req, ct);
        if (res.StatusCode == HttpStatusCode.Unauthorized) throw new UsageAuthException();
        if ((int)res.StatusCode == 429)
            throw new UsageRateLimitException(res.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(60));
        res.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
        var (s, sReset) = Window(doc.RootElement, "five_hour");
        var (w, wReset) = Window(doc.RootElement, "seven_day");
        return new UsageSnapshot(s, w, sReset, wReset);
    }

    private static (double?, DateTimeOffset?) Window(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var e) || e.ValueKind != JsonValueKind.Object) return (null, null);
        double? pct = null;
        foreach (var key in new[] { "utilization_precise", "utilization" })
            if (e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number) { pct = Math.Clamp(v.GetDouble(), 0, 100); break; }
        DateTimeOffset? reset = e.TryGetProperty("resets_at", out var r) && r.ValueKind == JsonValueKind.String
            && DateTimeOffset.TryParse(r.GetString(), out var d) ? d : null;
        return (pct, reset);
    }
}
