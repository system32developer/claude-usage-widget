using ClaudeUsageWidget;
using ClaudeUsageWidget.Localization;
using ClaudeUsageWidget.Settings;
using ClaudeUsageWidget.Shell;
using Microsoft.Win32;

namespace ClaudeUsageWidget.Tests;

public class MascotFaceTests
{
    [Theory]
    [InlineData(5, 10, "happy")]
    [InlineData(19.4, 10, "happy")]
    [InlineData(20, 10, "normal")]
    [InlineData(49.4, 10, "normal")]
    [InlineData(50, 10, "sweat")]
    [InlineData(79, 10, "sweat")]
    [InlineData(80, 10, "scared")]
    [InlineData(99, 10, "scared")]
    [InlineData(100, 10, "sleep")]
    [InlineData(30, 100, "dead")]
    [InlineData(100, 99.6, "dead")]
    public void Picks_face(double session, double weekly, string expected) =>
        Assert.Equal(expected, MascotFace.For(session, weekly));

    [Fact]
    public void Unknown_session_is_normal() => Assert.Equal("normal", MascotFace.For(null, null));
}

public class SettingsStoreTests
{
    private static string Temp() => Path.Combine(Path.GetTempPath(), "cuw-" + Guid.NewGuid(), "settings.json");

    [Fact]
    public void Defaults_when_file_missing()
    {
        var s = new SettingsStore(Temp()); s.Load();
        Assert.True(s.Current.ShowMascot);
        Assert.Equal(BarsMode.Both, s.Current.Bars);
    }

    [Fact]
    public void Defaults_when_file_corrupt()
    {
        var p = Temp(); Directory.CreateDirectory(Path.GetDirectoryName(p)!); File.WriteAllText(p, "{ nope");
        var s = new SettingsStore(p); s.Load();
        Assert.True(s.Current.StartWithWindows);
    }

    [Fact]
    public void Update_persists_and_raises_changed()
    {
        var p = Temp(); var s = new SettingsStore(p); var raised = 0; s.Changed += () => raised++;
        s.Update(a => { a.Bars = BarsMode.WeeklyOnly; a.FlipMascot = true; });
        var again = new SettingsStore(p); again.Load();
        Assert.Equal(BarsMode.WeeklyOnly, again.Current.Bars);
        Assert.True(again.Current.FlipMascot);
        Assert.Equal(1, raised);
    }
}

public class StringsTests
{
    [Fact]
    public void Ten_built_in_languages_are_complete()
    {
        Assert.Equal(10, Languages.All.Count);
        foreach (var (code, lang) in Languages.All)
        {
            Assert.Equal(Languages.Keys.Length, lang.Values.Length);
            Assert.All(lang.Values, v => Assert.False(string.IsNullOrWhiteSpace(v), code));
        }
    }

    [Fact]
    public void Custom_file_adds_a_language_and_falls_back_to_english()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cuw-lang-" + Guid.NewGuid());
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "it.json"), "{\"_name\":\"Italiano\",\"exit\":\"Esci\"}");
        File.WriteAllText(Path.Combine(dir, "bad.json"), "{ nope");
        Strings.LoadCustom(dir);
        Assert.Contains(Strings.Available(), a => a.Code == "it" && a.Name == "Italiano");
        Assert.DoesNotContain(Strings.Available(), a => a.Code == "bad");
        Strings.Use("it");
        Assert.Equal("Esci", Strings.T("exit"));
        Assert.Equal("Settings", Strings.T("settings"));
        Strings.LoadCustom(Path.Combine(dir, "none"));
        Strings.Use("en");
    }

    [Fact]
    public void Unknown_language_falls_back_to_english()
    {
        Strings.Use("xx");
        Assert.Equal("Exit", Strings.T("exit"));
    }
}

public class AutostartTests : IDisposable
{
    private readonly string _key = @"Software\ClaudeUsageWidgetTests\" + Guid.NewGuid();
    public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(_key, false);

    [Fact]
    public void Set_true_writes_exe_path_and_false_removes_it()
    {
        var a = new Autostart(_key, @"C:\x\app.exe");
        Assert.False(a.IsEnabled);
        a.Set(true);
        Assert.True(a.IsEnabled);
        using (var k = Registry.CurrentUser.OpenSubKey(_key)) Assert.Equal("\"C:\\x\\app.exe\"", k!.GetValue("ClaudeUsageWidget"));
        a.Set(false);
        Assert.False(a.IsEnabled);
    }
}

public class UpdateServiceTests
{
    [Theory]
    [InlineData("v1.0.1", true)]
    [InlineData("1.1.0", true)]
    [InlineData("v1.0.0", false)]
    [InlineData("v0.9.9", false)]
    [InlineData("nightly", false)]
    public void Compares_tags(string tag, bool newer) =>
        Assert.Equal(newer, ClaudeUsageWidget.UpdateService.IsNewer(tag, new Version(1, 0, 0)));

    private static System.Text.Json.JsonElement Release(string url, string name = "ClaudeUsageWidget-Setup.exe") =>
        System.Text.Json.JsonDocument.Parse($"{{\"assets\":[{{\"name\":\"{name}\",\"browser_download_url\":\"{url}\",\"digest\":\"sha256:abc\"}}]}}").RootElement;

    [Fact]
    public void Finds_installer_from_project_repo_with_digest()
    {
        var r = ClaudeUsageWidget.UpdateService.FindInstaller(Release("https://github.com/system32developer/claude-usage-widget/releases/download/v1.0.1/ClaudeUsageWidget-Setup.exe"));
        Assert.Equal("abc", r?.Sha256);
    }

    [Fact]
    public void Rejects_installer_from_other_hosts() =>
        Assert.Null(ClaudeUsageWidget.UpdateService.FindInstaller(Release("https://evil.example/ClaudeUsageWidget-Setup.exe")));

    [Fact]
    public void Ignores_non_setup_assets() =>
        Assert.Null(ClaudeUsageWidget.UpdateService.FindInstaller(Release("https://github.com/system32developer/claude-usage-widget/releases/download/v1/x.zip", "x.zip")));
}

public class ClaudePathsTests
{
    private static string Dir(bool withCredentials)
    {
        var d = Path.Combine(Path.GetTempPath(), "cuw-claude-" + Guid.NewGuid());
        Directory.CreateDirectory(d);
        if (withCredentials) File.WriteAllText(Path.Combine(d, ".credentials.json"), "{}");
        return d;
    }

    [Fact]
    public void Chosen_folder_wins() =>
        Assert.Equal("chosen-dir", ClaudeUsageWidget.Usage.ClaudePaths.Resolve("chosen-dir", Dir(true), "home-dir", () => null));

    [Fact]
    public void Env_dir_is_used_when_it_has_credentials()
    {
        var env = Dir(true);
        Assert.Equal(env, ClaudeUsageWidget.Usage.ClaudePaths.Resolve("", env, Dir(false), () => null));
    }

    [Fact]
    public void Falls_back_to_wsl_then_to_home()
    {
        var home = Dir(false);
        Assert.Equal("wsl-dir", ClaudeUsageWidget.Usage.ClaudePaths.Resolve("", null, home, () => "wsl-dir"));
        Assert.Equal(Path.Combine(home, ".claude"), ClaudeUsageWidget.Usage.ClaudePaths.Resolve("", null, home, () => null));
    }
}

public class ResetFormatTests
{
    private static string Tr(string k) => k switch { "unit_d" => "d", "unit_h" => "h", _ => "min" };

    [Fact]
    public void Formats_days_hours_minutes()
    {
        Assert.Equal("2 d 5 h", ClaudeUsageWidget.ResetFormat.Remaining(TimeSpan.FromHours(53), Tr));
        Assert.Equal("1 h 30 min", ClaudeUsageWidget.ResetFormat.Remaining(TimeSpan.FromMinutes(90), Tr));
        Assert.Equal("12 min", ClaudeUsageWidget.ResetFormat.Remaining(TimeSpan.FromMinutes(12), Tr));
    }

    [Fact]
    public void Never_shows_zero_or_negative() =>
        Assert.Equal("1 min", ClaudeUsageWidget.ResetFormat.Remaining(TimeSpan.FromSeconds(-5), Tr));
}

public class SettingsUpgradeTests
{
    [Fact]
    public void Old_settings_file_keeps_values_and_defaults_new_fields()
    {
        var p = Path.Combine(Path.GetTempPath(), "cuw-old-" + Guid.NewGuid(), "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllText(p, "{ \"FlipMascot\": true, \"Language\": \"es\", \"Bars\": \"WeeklyOnly\" }");
        var s = new ClaudeUsageWidget.Settings.SettingsStore(p); s.Load();
        Assert.True(s.Current.FlipMascot);
        Assert.Equal("es", s.Current.Language);
        Assert.Equal(ClaudeUsageWidget.Settings.BarsMode.WeeklyOnly, s.Current.Bars);
        Assert.Equal("", s.Current.ClaudeFolder);
        Assert.True(s.Current.ShowMascot);
    }
}

public class UsageCacheTests
{
    private static string Temp() => Path.Combine(Path.GetTempPath(), "cuw-cache-" + Guid.NewGuid(), "last-usage.json");

    [Fact]
    public void Round_trips_a_snapshot()
    {
        var p = Temp(); var at = DateTimeOffset.UtcNow;
        var snap = new ClaudeUsageWidget.Usage.UsageSnapshot(38, 5, at.AddHours(2), at.AddDays(2));
        ClaudeUsageWidget.Usage.UsageCache.Save(p, snap, at);
        var back = ClaudeUsageWidget.Usage.UsageCache.Load(p);
        Assert.Equal(38, back?.Snapshot.SessionPercent);
        Assert.Equal(5, back?.Snapshot.WeeklyPercent);
    }

    [Fact]
    public void Missing_or_corrupt_file_gives_null()
    {
        Assert.Null(ClaudeUsageWidget.Usage.UsageCache.Load(Temp()));
        var p = Temp(); Directory.CreateDirectory(Path.GetDirectoryName(p)!); File.WriteAllText(p, "{ nope");
        Assert.Null(ClaudeUsageWidget.Usage.UsageCache.Load(p));
    }

    [Fact]
    public void Old_when_stale_or_session_already_reset()
    {
        var now = DateTimeOffset.UtcNow;
        var fresh = new ClaudeUsageWidget.Usage.CachedUsage(new ClaudeUsageWidget.Usage.UsageSnapshot(1, 1, now.AddHours(1), null), now.AddMinutes(-1));
        var stale = fresh with { SavedAt = now.AddMinutes(-10) };
        var reset = new ClaudeUsageWidget.Usage.CachedUsage(new ClaudeUsageWidget.Usage.UsageSnapshot(1, 1, now.AddMinutes(-1), null), now.AddMinutes(-1));
        Assert.False(ClaudeUsageWidget.Usage.UsageCache.IsOld(fresh, now));
        Assert.True(ClaudeUsageWidget.Usage.UsageCache.IsOld(stale, now));
        Assert.True(ClaudeUsageWidget.Usage.UsageCache.IsOld(reset, now));
    }
}

public class TaskbarThemeTests
{
    [Theory]
    [InlineData(255, 255, 255, 1.0)]
    [InlineData(0, 0, 0, 0.0)]
    public void Luminance_of_extremes(double r, double g, double b, double expected) =>
        Assert.Equal(expected, ClaudeUsageWidget.Shell.TaskbarTheme.Luminance(r, g, b), 3);

    [Theory]
    [InlineData(0.9, false, true)]
    [InlineData(0.1, true, false)]
    [InlineData(0.5, true, true)]
    [InlineData(0.5, false, false)]
    public void Hysteresis_keeps_the_current_choice_in_the_grey_zone(double lum, bool current, bool expected) =>
        Assert.Equal(expected, ClaudeUsageWidget.Shell.TaskbarTheme.IsLight(lum, current));

    [Fact]
    public void Area_outside_the_screen_is_not_sampled() =>
        Assert.Null(ClaudeUsageWidget.Shell.TaskbarTheme.SampleLuminance(new System.Drawing.Rectangle(-50, 0, 10, 10)));
}
