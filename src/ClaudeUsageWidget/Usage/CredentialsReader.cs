using System.IO;
using System.Text.Json;

namespace ClaudeUsageWidget.Usage;

public static class CredentialsReader
{
    public static string DefaultPath => ClaudePaths.Credentials;

    public static string? ReadAccessToken(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var doc = JsonDocument.Parse(stream);
            return doc.RootElement.GetProperty("claudeAiOauth").GetProperty("accessToken").GetString();
        }
        catch (Exception e) when (e is IOException or JsonException or KeyNotFoundException
                                     or InvalidOperationException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
