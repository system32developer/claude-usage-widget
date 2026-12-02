using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ClaudeUsageWidget.Localization;
using ClaudeUsageWidget.Settings;
using ClaudeUsageWidget.Shell;
using ClaudeUsageWidget.Usage;
using Microsoft.Win32;

namespace ClaudeUsageWidget;

public partial class WidgetWindow : Window
{
    private const int GWL_EXSTYLE = -20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;

    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int h2, uint flags);

    private const uint SWP_ASYNCWINDOWPOS = 0x4000;
    private const int GWL_STYLE = -16;
    private const int WS_POPUP = unchecked((int)0x80000000), WS_CHILD = 0x40000000;
    [DllImport("user32.dll")] private static extern IntPtr FindWindow(string cls, string? title);
    [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll")] private static extern IntPtr SetParent(IntPtr child, IntPtr parent);

    private readonly SettingsStore _settings;
    private readonly Dictionary<string, BitmapSource[][]> _faces = new();
    private BitmapSource[][] _variants = [];
    private readonly DispatcherTimer _anim = new() { Interval = TimeSpan.FromMilliseconds(80) };
    private BitmapSource[] _frames = [];
    private int _frame;
    private UsageState _state = new(null, false);
    private string _face = "";

    public WidgetWindow(UsageService usage, SettingsStore settings, Action openSettings, Action exit)
    {
        _settings = settings;
        InitializeComponent();
        MenuSettings.Click += (_, _) => openSettings();
        MenuExit.Click += (_, _) => exit();
        // The taskbar also reacts to a right click inside its window; open our menu once that has settled.
        Root.ContextMenuOpening += (_, e) =>
        {
            e.Handled = true;
            Dispatcher.BeginInvoke(() => { var m = Root.ContextMenu; m.PlacementTarget = Root; m.IsOpen = true; }, DispatcherPriority.ApplicationIdle);
        };
        void Labels() { MenuSettings.Header = Strings.T("settings"); MenuExit.Header = Strings.T("exit"); }
        Labels();
        Strings.LanguageChanged += () => Dispatcher.Invoke(Labels);
        _light = SystemLight();
        ApplyColors(_light);
        ApplyLayout();
        Render(_state);
        Root.ToolTipOpening += (_, _) => Root.ToolTip = BuildTip();
        usage.Changed += s => Dispatcher.Invoke(() => Render(s));
        settings.Changed += () => Dispatcher.Invoke(() => { ApplyLayout(); Render(_state); });

        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
            ((HwndSource)PresentationSource.FromVisual(this)!).AddHook(WindowProc);
            Place();
            Dispatcher.BeginInvoke(RefreshTheme, DispatcherPriority.ApplicationIdle);
        };
        _anim.Tick += (_, _) =>
        {
            if (_frames.Length == 0 || !Mascot.IsVisible) return;
            _frame = (_frame + 1) % _frames.Length;
            if (_frame == 0 && _variants.Length > 1) _frames = _variants[Random.Shared.Next(_variants.Length)];
            Mascot.Source = _frames[_frame];
        };
        _anim.Start();
        var countdown = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        countdown.Tick += (_, _) => Render(_state);
        countdown.Start();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
        timer.Tick += (_, _) => Place();
        timer.Start();
        SystemEvents.DisplaySettingsChanged += (_, _) => Dispatcher.Invoke(Place);
        // The taskbar colour can change at any time (theme switch, Windhawk, wallpaper under a transparent bar).
        var theme = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        theme.Tick += (_, _) => RefreshTheme();
        theme.Start();
        SystemEvents.UserPreferenceChanged += (_, _) => Dispatcher.Invoke(RefreshTheme);
    }

    private bool _light;
    private bool _themed;

    // The widget lives inside Explorer's taskbar window, so its message handling must never stall the taskbar.
    // Same set of messages FluentFlyout drops: UI Automation queries, show/position/size notifications and IME.
    private static IntPtr WindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            case 0x003D: // WM_GETOBJECT
            case 0x0018: // WM_SHOWWINDOW
            case 0x0046: // WM_WINDOWPOSCHANGING
            case 0x0083: // WM_NCCALCSIZE
            case 0x0281: // WM_IME_SETCONTEXT
            case 0x0282: // WM_IME_NOTIFY
                handled = true;
                return IntPtr.Zero;
        }
        return IntPtr.Zero;
    }

    private void OnImageFailed(object s, ExceptionRoutedEventArgs e) =>
        System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "widget-image-error.txt"), e.ErrorException.ToString());

    // Child of the taskbar window (as FluentFlyout does): it follows the taskbar's own z-order, so restoring a
    // window no longer hides it. Re-parents if Explorer restarted.
    private static bool Embed(IntPtr h)
    {
        var taskbar = FindWindow("Shell_TrayWnd", null);
        if (taskbar == IntPtr.Zero) return false;
        if (GetParent(h) != taskbar)
        {
            SetWindowLong(h, GWL_STYLE, (GetWindowLong(h, GWL_STYLE) & ~WS_POPUP) | WS_CHILD);
            SetParent(h, taskbar);
        }
        return true;
    }

    private void Place()
    {
        var h = new WindowInteropHelper(this).Handle;
        if (h == IntPtr.Zero) return;
        var dpi = VisualTreeHelper.GetDpi(this);
        var size = new Size(Width * dpi.DpiScaleX, Height * dpi.DpiScaleY);
        var bar = TaskbarLocator.GetTaskbarRect();
        var o = TaskbarLocator.WidgetOrigin(bar, size);
        if (Embed(h))
            // HWND_TOP keeps us above the taskbar's XAML content; ASYNCWINDOWPOS so the call never blocks Explorer's thread.
            SetWindowPos(h, IntPtr.Zero, (int)(o.X - bar.Left), (int)(o.Y - bar.Top), (int)size.Width, (int)size.Height,
                SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS | SWP_SHOWWINDOW);
        else
            SetWindowPos(h, HWND_TOPMOST, (int)o.X, (int)o.Y, (int)size.Width, (int)size.Height, SWP_NOACTIVATE | SWP_SHOWWINDOW);
    }

    private static bool SystemLight() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0) is int v && v == 1;

    // Reads the real colour just right of the widget; falls back to the Windows theme if it can't be read.
    private void RefreshTheme()
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        var size = new Size(Width * dpi.DpiScaleX, Height * dpi.DpiScaleY);
        var o = TaskbarLocator.WidgetOrigin(TaskbarLocator.GetTaskbarRect(), size);
        var lum = TaskbarTheme.SampleLuminance(new System.Drawing.Rectangle((int)(o.X + size.Width + 6), (int)(o.Y + size.Height / 2 - 8), 12, 16));
        var light = lum is { } l ? TaskbarTheme.IsLight(l, _light) : SystemLight();
        if (_themed && light == _light) return;
        _themed = true;
        _light = light;
        ApplyColors(light);
        Render(_state);
    }

    private void ApplyColors(bool light)
    {
        var text = new SolidColorBrush(light ? Color.FromRgb(0x1A, 0x1A, 0x1A) : Colors.White);
        var track = new SolidColorBrush(light ? Color.FromArgb(0x30, 0, 0, 0) : Color.FromArgb(0x30, 255, 255, 255));
        SessionText.Foreground = WeeklyText.Foreground = text;
        SessionTrack.Background = WeeklyTrack.Background = track;
    }

    private void ApplyLayout()
    {
        var s = _settings.Current;
        Mascot.Visibility = s.ShowMascot ? Visibility.Visible : Visibility.Collapsed;
        MascotCol.Width = new GridLength(s.ShowMascot ? 40 : 0);
        GapCol.Width = new GridLength(s.ShowMascot ? 6 : 0);
        MascotFlip.ScaleX = s.FlipMascot ? -1 : 1;
        Width = (s.ShowMascot ? 46 : 0) + 144 + (s.ShowReset ? 70 : 0);

        var session = s.Bars != BarsMode.WeeklyOnly;
        var weekly = s.Bars != BarsMode.SessionOnly;
        var both = session && weekly;
        var vis = (bool on) => on ? Visibility.Visible : Visibility.Collapsed;
        SessionTrack.Visibility = SessionText.Visibility = vis(session);
        WeeklyTrack.Visibility = WeeklyText.Visibility = vis(weekly);
        SessionTrack.Margin = new Thickness(0, both ? 9 : 16, 0, 0);
        SessionText.Margin = new Thickness(0, both ? 5 : 12, 0, 0);
        WeeklyTrack.Margin = new Thickness(0, both ? 25 : 16, 0, 0);
        WeeklyText.Margin = new Thickness(0, both ? 21 : 12, 0, 0);
        Place();
    }

    private void Render(UsageState state)
    {
        _state = state;
        var snap = state.Snapshot;
        ShowValue(snap?.SessionPercent, snap?.SessionResetsAt, SessionText, SessionFill);
        ShowValue(snap?.WeeklyPercent, snap?.WeeklyResetsAt, WeeklyText, WeeklyFill);
        Root.Opacity = state.Stale ? 0.5 : 1;
        Root.ToolTip = BuildTip();
        SetFace(MascotFace.For(snap?.SessionPercent, snap?.WeeklyPercent));
    }

    // Hover text: when each visible bar resets, e.g. "Session: Resets in 2 h 14 min".
    private string? BuildTip()
    {
        var s = _state.Snapshot;
        if (s is null) return null;
        var now = DateTimeOffset.Now;
        var lines = new List<string>();
        void Add(string label, DateTimeOffset? at, bool visible)
        {
            if (visible && at is { } t)
                lines.Add($"{Strings.T(label)}: {string.Format(Strings.T("resets_in"), ResetFormat.Remaining(t - now, Strings.T))}");
        }
        Add("session", s.SessionResetsAt, _settings.Current.Bars != BarsMode.WeeklyOnly);
        Add("weekly", s.WeeklyResetsAt, _settings.Current.Bars != BarsMode.SessionOnly);
        return lines.Count == 0 ? null : string.Join(Environment.NewLine, lines);
    }

    // "38%" plus, when enabled, the time left until the limit resets in a lighter weight.
    private void ShowValue(double? pct, DateTimeOffset? resetAt, TextBlock text, Border fill)
    {
        text.Inlines.Clear();
        text.Inlines.Add(new System.Windows.Documents.Run(pct is null ? "--%" : $"{Math.Round(pct.Value)}%"));
        if (_settings.Current.ShowReset && pct is not null && resetAt is { } t && text.Foreground is SolidColorBrush fg)
            text.Inlines.Add(new System.Windows.Documents.Run("  " + ResetFormat.Remaining(t - DateTimeOffset.Now, Strings.T))
            {
                FontSize = 10.5, FontWeight = FontWeights.Normal, Foreground = new SolidColorBrush(fg.Color) { Opacity = 0.7 },
            });
        fill.Width = pct ?? 0;
    }

    private void SetFace(string face)
    {
        if (face == _face) return;
        _face = face;
        if (!_faces.TryGetValue(face, out var variants)) _faces[face] = variants = LoadVariants(face);
        _variants = variants;
        _frames = _variants[Random.Shared.Next(_variants.Length)];
        _frame = 0;
        Mascot.Source = _frames[0];
    }

    // Six animations per expression; each sheet is 6 columns x 4 rows of 128 px frames.
    private static BitmapSource[][] LoadVariants(string face) =>
        Enumerable.Range(1, 6).Select(v =>
        {
            var sheet = new BitmapImage();
            sheet.BeginInit();
            sheet.UriSource = new Uri($"pack://application:,,,/Assets/anim-{face}-{v}.png");
            sheet.CacheOption = BitmapCacheOption.OnLoad;
            sheet.EndInit();
            sheet.Freeze();
            return Enumerable.Range(0, 24).Select(i =>
            {
                var f = new CroppedBitmap(sheet, new Int32Rect(i % 6 * 128, i / 6 * 128, 128, 128));
                f.Freeze();
                return (BitmapSource)f;
            }).ToArray();
        }).ToArray();
}
