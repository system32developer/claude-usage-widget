using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace ClaudeUsageWidget;

public enum UpdateResult { NotInstalled, UpToDate, Installing, Failed }

// Checks the latest GitHub release and, if newer, runs its Setup.exe silently (the installer closes this app and relaunches it).
public sealed class UpdateService
{
    private const string Repo = "system32developer/claude-usage-widget";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(5), DefaultRequestHeaders = { { "User-Agent", "claude-usage-widget" } } };

    // Inno Setup places unins000.exe next to the app; a dev build does not have it.
    public static bool IsInstalled => File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"));

    public static bool IsNewer(string tag, Version current) =>
        Version.TryParse(tag.TrimStart('v', 'V'), out var latest) && latest > current;

    public static (string Url, string? Sha256)? FindInstaller(JsonElement release)
    {
        if (!release.TryGetProperty("assets", out var assets)) return null;
        foreach (var a in assets.EnumerateArray())
        {
            var name = a.GetProperty("name").GetString() ?? "";
            var url = a.GetProperty("browser_download_url").GetString() ?? "";
            if (!name.EndsWith("Setup.exe", StringComparison.OrdinalIgnoreCase)) continue;
            if (!url.StartsWith($"https://github.com/{Repo}/releases/", StringComparison.Ordinal)) continue;
            var digest = a.TryGetProperty("digest", out var d) ? d.GetString() : null;
            return (url, digest is not null && digest.StartsWith("sha256:") ? digest[7..] : null);
        }
        return null;
    }

    public async Task<UpdateResult> CheckAndApplyAsync()
    {
        if (!IsInstalled) return UpdateResult.NotInstalled;
        try
        {
            using var doc = JsonDocument.Parse(await Http.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest"));
            var current = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0);
            if (!IsNewer(doc.RootElement.GetProperty("tag_name").GetString() ?? "", current)) return UpdateResult.UpToDate;
            if (FindInstaller(doc.RootElement) is not { } installer) return UpdateResult.UpToDate;

            var path = Path.Combine(Path.GetTempPath(), "ClaudeUsageWidget-Setup.exe");
            await File.WriteAllBytesAsync(path, await Http.GetByteArrayAsync(installer.Url));
            if (installer.Sha256 is { } expected)
            {
                using var fs = File.OpenRead(path);
                if (!Convert.ToHexString(await SHA256.HashDataAsync(fs)).Equals(expected, StringComparison.OrdinalIgnoreCase))
                    return UpdateResult.Failed;
            }
            Process.Start(new ProcessStartInfo(path, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS") { UseShellExecute = true });
            return UpdateResult.Installing;
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or IOException or KeyNotFoundException or TaskCanceledException)
        {
            return UpdateResult.Failed;
        }
    }
}
