using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ClaudeUsageWidget.Usage;

// Renews Claude Code's sign-in the way Claude Code does when its access token has expired, and writes the result back
// to the same file so Claude Code keeps working (the refresh token may rotate). It never touches a token that is still valid.
public static class TokenRefresher
{
    private const string TokenUrl = "https://platform.claude.com/v1/oauth/token";
    private const string ClientId = "9d1c250a-e61b-44d9-88ed-5944d1962f5e"; // Claude Code's public OAuth client id

    public static async Task<bool> RefreshIfExpiredAsync(HttpClient http, string path, DateTimeOffset now, CancellationToken ct = default)
    {
        try
        {
            var oauth = Read(path)?["claudeAiOauth"]?.AsObject();
            var refresh = oauth?["refreshToken"]?.GetValue<string>();
            var nowMs = now.ToUnixTimeMilliseconds();
            if (oauth is null || string.IsNullOrEmpty(refresh)) return false;
            if (nowMs < (oauth["expiresAt"]?.GetValue<long>() ?? 0) - 60_000) return false;
            if ((oauth["refreshTokenExpiresAt"]?.GetValue<long>() ?? long.MaxValue) < nowMs) return false;

            var scope = string.Join(' ', oauth["scopes"]?.AsArray().Select(s => s?.GetValue<string>()).OfType<string>() ?? []);
            using var res = await http.PostAsJsonAsync(TokenUrl,
                new { grant_type = "refresh_token", refresh_token = refresh, client_id = ClientId, scope }, ct);
            if (!res.IsSuccessStatusCode) return false;
            using var reply = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
            var r = reply.RootElement;
            var access = r.GetProperty("access_token").GetString();
            if (string.IsNullOrEmpty(access)) return false;

            // Claude Code may have refreshed while we waited: reread, and only write if the file is still as we found it.
            var root = Read(path);
            var current = root?["claudeAiOauth"]?.AsObject();
            if (current is null || current["refreshToken"]?.GetValue<string>() != refresh) return false;

            current["accessToken"] = access;
            current["expiresAt"] = nowMs + r.GetProperty("expires_in").GetInt64() * 1000;
            if (r.TryGetProperty("refresh_token", out var newRefresh) && newRefresh.GetString() is { Length: > 0 } rt)
                current["refreshToken"] = rt;
            if (r.TryGetProperty("refresh_token_expires_in", out var life) && life.ValueKind == JsonValueKind.Number)
                current["refreshTokenExpiresAt"] = nowMs + life.GetInt64() * 1000;

            var temp = path + ".tmp";
            File.WriteAllText(temp, root!.ToJsonString());
            File.Move(temp, path, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or JsonException or HttpRequestException or TaskCanceledException
                                     or InvalidOperationException or KeyNotFoundException or FormatException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static JsonObject? Read(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return JsonNode.Parse(stream)?.AsObject();
    }
}
