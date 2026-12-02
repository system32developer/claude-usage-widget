using System.Reflection;
using System.Windows;
using ClaudeUsageWidget.Localization;
using ClaudeUsageWidget.Settings;
using ClaudeUsageWidget.Usage;
using Wpf.Ui.Controls;

namespace ClaudeUsageWidget;

public partial class SettingsWindow : FluentWindow
{
    private string[] _languageCodes = ["auto"];
    private readonly SettingsStore _store;
    private bool _loading;
    private int _page;

    private readonly UsageService _usage;

    public SettingsWindow(SettingsStore store, UsageService usage)
    {
        _store = store;
        _usage = usage;
        InitializeComponent();
        VersionText.Text = "v" + (Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "");
        Loaded += (_, _) => Wpf.Ui.Appearance.SystemThemeWatcher.Watch(this);
        Strings.LanguageChanged += ApplyStrings;
        Closed += (_, _) => Strings.LanguageChanged -= ApplyStrings;

        void OnUsage(UsageState _) => Dispatcher.Invoke(RenderUsage);
        _usage.Changed += OnUsage;
        var clock = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        clock.Tick += (_, _) => RenderUsage();
        clock.Start();
        Closed += (_, _) => { _usage.Changed -= OnUsage; clock.Stop(); };
        RenewToken.Click += (_, _) => Save(s => s.RenewToken = RenewToken.IsChecked == true);
        ShowReset.Click += (_, _) => Save(s => s.ShowReset = ShowReset.IsChecked == true);
        NavHome.Click += (_, _) => Select(0);
        NavWidget.Click += (_, _) => Select(1);
        NavSystem.Click += (_, _) => Select(2);
        ShowMascot.Click += (_, _) => Save(s => s.ShowMascot = ShowMascot.IsChecked == true);
        FlipMascot.Click += (_, _) => Save(s => s.FlipMascot = FlipMascot.IsChecked == true);
        StartWithWindows.Click += (_, _) => Save(s => s.StartWithWindows = StartWithWindows.IsChecked == true);
        Bars.SelectionChanged += (_, _) => { if (!_loading && Bars.SelectedIndex >= 0) Save(s => s.Bars = (BarsMode)Bars.SelectedIndex); };
        Language.SelectionChanged += (_, _) => { if (!_loading && Language.SelectedIndex >= 0) Save(s => s.Language = _languageCodes[Language.SelectedIndex]); };
        OpenLanguageFolder.Click += (_, _) =>
        {
            System.IO.Directory.CreateDirectory(Strings.CustomFolder);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Strings.CustomFolder) { UseShellExecute = true });
        };
        ChooseFolder.Click += (_, _) =>
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog { InitialDirectory = ClaudePaths.ConfigDir };
            if (dialog.ShowDialog(this) == true) Save(s => s.ClaudeFolder = dialog.FolderName);
            RefreshClaudeStatus();
        };
        ResetFolder.Click += (_, _) => { Save(s => s.ClaudeFolder = ""); RefreshClaudeStatus(); };
        CheckUpdates.Click += async (_, _) =>
        {
            UpdateStatus.Text = Strings.T("update_checking");
            UpdateStatus.Text = Strings.T((await new UpdateService().CheckAndApplyAsync()) switch
            {
                UpdateResult.UpToDate => "update_none",
                UpdateResult.Installing => "update_installing",
                UpdateResult.NotInstalled => "update_dev",
                _ => "update_failed",
            });
        };
        ApplyStrings();
    }

    // Pages: 0 = Home (the only one that shows the version), 1 = Widget, 2 = System.
    private void Select(int page)
    {
        _page = page;
        static Visibility Vis(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
        PageHome.Visibility = Vis(page == 0);
        PageWidget.Visibility = Vis(page == 1);
        PageSystem.Visibility = Vis(page == 2);
        NavHomeBg.Visibility = NavHomeBar.Visibility = Vis(page == 0);
        NavWidgetBg.Visibility = NavWidgetBar.Visibility = Vis(page == 1);
        NavSystemBg.Visibility = NavSystemBar.Visibility = Vis(page == 2);
        VersionText.Visibility = Vis(page == 0);
        PageTitle.Text = page switch { 0 => "Claude Usage Widget", 1 => Strings.T("section_widget"), _ => Strings.T("section_system") };
        if (page == 2) RefreshClaudeStatus();
    }

    // Live usage on the Home page: percentage and when each limit resets.
    private void RenderUsage()
    {
        var snap = _usage.Latest?.Snapshot;
        string Line(double? pct, DateTimeOffset? at) =>
            pct is null ? "--" : $"{Math.Round(pct.Value)}%" + (at is { } t
                ? "  ·  " + string.Format(Strings.T("resets_in"), ResetFormat.Remaining(t - DateTimeOffset.Now, Strings.T)) : "");
        SessionInfo.Text = Line(snap?.SessionPercent, snap?.SessionResetsAt);
        WeeklyInfo.Text = Line(snap?.WeeklyPercent, snap?.WeeklyResetsAt);
    }

    private void RefreshClaudeStatus()
    {
        var found = CredentialsReader.ReadAccessToken(ClaudePaths.Credentials) is not null;
        ClaudeStatus.Text = Strings.T(found ? "connected" : "not_found");
        ClaudeStatus.ToolTip = ClaudePaths.ConfigDir;
    }

    private void Save(Action<AppSettings> change)
    {
        if (!_loading) _store.Update(change);
    }

    private void ApplyStrings()
    {
        _loading = true;
        var s = _store.Current;
        FlowDirection = Strings.IsRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Title = TitleBar.Title = Strings.T("settings");
        NavHome.ToolTip = Strings.T("home");
        Select(_page);
        NavWidget.ToolTip = Strings.T("section_widget");
        NavSystem.ToolTip = Strings.T("section_system");
        ShowMascotCard.Header = Strings.T("show_mascot");
        FlipMascotCard.Header = Strings.T("flip_mascot");
        ShowResetCard.Header = Strings.T("show_reset");
        RenewTokenCard.Header = Strings.T("renew_token");
        SessionCard.Header = Strings.T("session");
        WeeklyCard.Header = Strings.T("weekly");
        BarsCard.Header = Strings.T("bars");
        StartCard.Header = Strings.T("start_with_windows");
        LanguageCard.Header = Strings.T("language");
        LanguageFolderCard.Header = Strings.T("open_language_folder");
        ClaudeFolderCard.Header = Strings.T("claude_folder");
        ChooseFolder.Content = Strings.T("choose");
        ResetFolder.Content = Strings.T("lang_auto");
        UpdatesCard.Header = Strings.T("updates");
        CheckUpdates.Content = Strings.T("check_updates");
        ShowMascot.IsChecked = s.ShowMascot;
        FlipMascot.IsChecked = s.FlipMascot;
        ShowReset.IsChecked = s.ShowReset;
        RenewToken.IsChecked = s.RenewToken;
        RenderUsage();
        StartWithWindows.IsChecked = s.StartWithWindows;
        Bars.ItemsSource = new[] { Strings.T("bars_both"), Strings.T("bars_session"), Strings.T("bars_weekly") };
        Bars.SelectedIndex = (int)s.Bars;
        var available = Strings.Available();
        _languageCodes = ["auto", ..available.Select(a => a.Code)];
        Language.ItemsSource = new[] { Strings.T("lang_auto") }.Concat(available.Select(a => a.Name)).ToList();
        Language.SelectedIndex = Math.Max(0, Array.IndexOf(_languageCodes, s.Language));
        RefreshClaudeStatus();
        _loading = false;
    }
}
