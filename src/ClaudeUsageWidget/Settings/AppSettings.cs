using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClaudeUsageWidget.Settings;

public enum BarsMode { Both, SessionOnly, WeeklyOnly }

public class AppSettings
{
    public bool ShowMascot { get; set; } = true;
    public bool FlipMascot { get; set; }
    public bool ShowReset { get; set; } = true;
    public BarsMode Bars { get; set; } = BarsMode.Both;
    public bool StartWithWindows { get; set; } = true;
    public string Language { get; set; } = "en";
    public string ClaudeFolder { get; set; } = "";
    public bool RenewToken { get; set; } = true;
}

public sealed class SettingsStore(string path)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClaudeUsageWidget", "settings.json");

    public AppSettings Current { get; private set; } = new();
    public event Action? Changed;

    public void Load()
    {
        try { Current = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Options) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { Current = new(); }
    }

    public void Update(Action<AppSettings> mutate)
    {
        mutate(Current);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(Current, Options));
        Changed?.Invoke();
    }
}
