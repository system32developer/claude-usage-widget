using System.Windows;
using ClaudeUsageWidget.Localization;
using ClaudeUsageWidget.Settings;
using ClaudeUsageWidget.Shell;
using ClaudeUsageWidget.Usage;

namespace ClaudeUsageWidget;

public partial class App : Application
{
    private Mutex? _single;
    private UsageService? _usage;
    private Tray? _tray;
    private SettingsWindow? _settingsWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        _single = new Mutex(true, "ClaudeUsageWidget.Single", out var first);
        if (!first) { Shutdown(); return; }

        Wpf.Ui.Appearance.ApplicationThemeManager.ApplySystemTheme();
        var store = new SettingsStore(SettingsStore.DefaultPath);
        var firstRun = !System.IO.File.Exists(SettingsStore.DefaultPath);
        store.Load();
        Strings.LoadCustom(Strings.CustomFolder);
        Strings.WriteTemplate(Strings.CustomFolder);
        Strings.Use(store.Current.Language);
        ClaudePaths.Override = store.Current.ClaudeFolder;
        // The installer passes its wizard choices on first install.
        var langArg = e.Args.FirstOrDefault(x => x.StartsWith("--lang="))?[7..];
        var folderArg = e.Args.FirstOrDefault(x => x.StartsWith("--claude-folder="))?[16..];
        if (firstRun && (!string.IsNullOrEmpty(langArg) || !string.IsNullOrEmpty(folderArg)))
        {
            store.Update(s =>
            {
                if (!string.IsNullOrEmpty(langArg)) s.Language = langArg;
                if (!string.IsNullOrEmpty(folderArg)) s.ClaudeFolder = folderArg;
            });
            Strings.Use(store.Current.Language);
            ClaudePaths.Override = store.Current.ClaudeFolder;
            if (!string.IsNullOrEmpty(langArg)) firstRun = false;
        }
        if (firstRun) new LanguageDialog(store).ShowDialog();

        var autostart = new Autostart(Autostart.DefaultRunKey, Environment.ProcessPath!);
        autostart.Set(store.Current.StartWithWindows);
        store.Changed += () =>
        {
            Strings.Use(store.Current.Language);
            ClaudePaths.Override = store.Current.ClaudeFolder;
            if (_usage is not null) _usage.RenewToken = store.Current.RenewToken;
            autostart.Set(store.Current.StartWithWindows);
        };

        _usage = new UsageService { RenewToken = store.Current.RenewToken };
        new WidgetWindow(_usage, store, () => OpenSettings(store), Shutdown).Show();
        _tray = new Tray(() => OpenSettings(store), Shutdown);
        _usage.Start();
        _ = CheckUpdatesLoop();
        if (e.Args.Contains("--settings")) OpenSettings(store);
    }

    private static async Task CheckUpdatesLoop()
    {
        var updates = new UpdateService();
        while (true)
        {
            await updates.CheckAndApplyAsync();
            await Task.Delay(TimeSpan.FromHours(6));
        }
    }

    private void OpenSettings(SettingsStore store)
    {
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(store, _usage!);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
        }
        _settingsWindow.Activate();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _usage?.Dispose();
        _single?.Dispose();
        base.OnExit(e);
    }
}
