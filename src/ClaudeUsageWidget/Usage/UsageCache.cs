using System.IO;
using System.Text.Json;

namespace ClaudeUsageWidget.Usage;

// Last good reading, kept on disk so the widget shows numbers right away on startup even if the server throttles us.
public record CachedUsage(UsageSnapshot Snapshot, DateTimeOffset SavedAt);

public static class UsageCache
{
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClaudeUsageWidget", "last-usage.json");

    public static void Save(string path, UsageSnapshot snapshot, DateTimeOffset at)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(new CachedUsage(snapshot, at)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static CachedUsage? Load(string path)
    {
        try { return JsonSerializer.Deserialize<CachedUsage>(File.ReadAllText(path)); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }

    // Old when it is over 5 minutes old or the session limit it describes has already reset.
    public static bool IsOld(CachedUsage c, DateTimeOffset now) =>
        now - c.SavedAt > TimeSpan.FromMinutes(5) || c.Snapshot.SessionResetsAt < now;
}
