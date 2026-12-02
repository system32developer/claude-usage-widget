using System.Globalization;
using System.IO;
using System.Text.Json;

namespace ClaudeUsageWidget.Localization;

public static class Strings
{
    private static readonly Dictionary<string, (string Name, Dictionary<string, string> Map)> Custom = new();
    private static string _code = "en";

    public static event Action? LanguageChanged;
    public static bool IsRtl { get; private set; }

    public static string CustomFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClaudeUsageWidget", "languages");

    // Built-in languages first, then custom files (a custom file with a built-in code replaces it).
    public static IReadOnlyList<(string Code, string Name)> Available()
    {
        var list = Languages.All.Where(l => !Custom.ContainsKey(l.Key)).Select(l => (l.Key, l.Value.Name)).ToList();
        list.AddRange(Custom.Select(c => (c.Key, c.Value.Name)));
        return list;
    }

    // Reads every *.json in the folder (files starting with "_" are ignored); keys missing in a file fall back to English.
    public static void LoadCustom(string dir)
    {
        Custom.Clear();
        if (!Directory.Exists(dir)) return;
        foreach (var file in Directory.EnumerateFiles(dir, "*.json"))
        {
            var code = Path.GetFileNameWithoutExtension(file);
            if (code.StartsWith('_')) continue;
            try
            {
                var map = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file));
                if (map is null) continue;
                Custom[code] = (map.GetValueOrDefault("_name", code), map);
            }
            catch (Exception e) when (e is JsonException or IOException) { }
        }
    }

    public static void WriteTemplate(string dir)
    {
        Directory.CreateDirectory(dir);
        var map = new Dictionary<string, string> { ["_name"] = "My language", ["_rtl"] = "false" };
        for (var i = 0; i < Languages.Keys.Length; i++) map[Languages.Keys[i]] = Languages.All["en"].Values[i];
        File.WriteAllText(Path.Combine(dir, "_template.json"),
            JsonSerializer.Serialize(map, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    }

    public static void Use(string setting)
    {
        var code = setting == "auto" ? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName : setting;
        _code = Custom.ContainsKey(code) || Languages.All.ContainsKey(code) ? code : "en";
        IsRtl = _code == "ar" || (Custom.TryGetValue(_code, out var c) && c.Map.GetValueOrDefault("_rtl") == "true");
        LanguageChanged?.Invoke();
    }

    public static string T(string key)
    {
        if (Custom.TryGetValue(_code, out var c) && c.Map.TryGetValue(key, out var v) && v.Length > 0) return v;
        var i = Array.IndexOf(Languages.Keys, key);
        if (i < 0) return key;
        if (!Custom.ContainsKey(_code) && Languages.All.TryGetValue(_code, out var l)) return l.Values[i];
        return Languages.All["en"].Values[i];
    }
}
