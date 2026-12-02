using System.IO;

namespace ClaudeUsageWidget.Usage;

public static class ClaudePaths
{
    private static string? _wslCache;
    private static DateTimeOffset _wslCheckedAt = DateTimeOffset.MinValue;

    // Folder picked in Settings; empty means automatic.
    public static string Override { get; set; } = "";

    public static string ConfigDir => Resolve(Override, Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR"),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), FindInWsl);

    public static string Credentials => Path.Combine(ConfigDir, ".credentials.json");
    public static string Projects => Path.Combine(ConfigDir, "projects");

    // Order: user choice, CLAUDE_CONFIG_DIR, ~/.claude, then a WSL distro that has credentials. Falls back to ~/.claude.
    public static string Resolve(string? chosen, string? envDir, string home, Func<string?> wsl)
    {
        if (!string.IsNullOrWhiteSpace(chosen)) return chosen;
        var userDefault = Path.Combine(home, ".claude");
        foreach (var dir in new[] { envDir, userDefault })
            if (!string.IsNullOrWhiteSpace(dir) && File.Exists(Path.Combine(dir, ".credentials.json"))) return dir;
        return wsl() ?? (string.IsNullOrWhiteSpace(envDir) ? userDefault : envDir);
    }

    // Looks for \wsl.localhost\<distro>\home\<user>\.claude; cached for 5 minutes because it can be slow.
    private static string? FindInWsl()
    {
        if (DateTimeOffset.UtcNow - _wslCheckedAt < TimeSpan.FromMinutes(5)) return _wslCache;
        _wslCheckedAt = DateTimeOffset.UtcNow;
        _wslCache = null;
        try
        {
            foreach (var distro in Directory.EnumerateDirectories(@"\wsl.localhost"))
            {
                var home = Path.Combine(distro, "home");
                if (!Directory.Exists(home)) continue;
                foreach (var user in Directory.EnumerateDirectories(home))
                {
                    var dir = Path.Combine(user, ".claude");
                    if (File.Exists(Path.Combine(dir, ".credentials.json"))) return _wslCache = dir;
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return _wslCache;
    }
}
