using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using ClaudeUsageWidget.Localization;
using Hardcodet.Wpf.TaskbarNotification;

namespace ClaudeUsageWidget;

public sealed class Tray : IDisposable
{
    private readonly TaskbarIcon _icon;
    private readonly ContextMenu _menu = new();
    private Window? _owner;

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint hwnd);
    private readonly MenuItem _settings = new() { Icon = new Wpf.Ui.Controls.SymbolIcon(Wpf.Ui.Controls.SymbolRegular.Settings20) };
    private readonly MenuItem _exit = new() { Icon = new Wpf.Ui.Controls.SymbolIcon(Wpf.Ui.Controls.SymbolRegular.Dismiss20) };

    public Tray(Action openSettings, Action exit)
    {
        _menu.Items.Add(_settings);
        _menu.Items.Add(_exit);
        _settings.Click += (_, _) => openSettings();
        _exit.Click += (_, _) => exit();

        var stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/anim-normal-1.png")).Stream;
        using var sheet = new Bitmap(stream);
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(sheet, new Rectangle(0, 0, 32, 32), new Rectangle(0, 0, 128, 128), GraphicsUnit.Pixel);
        }
        _icon = new TaskbarIcon { Icon = Icon.FromHandle(bmp.GetHicon()), ToolTipText = "Claude usage" };
        _icon.TrayMouseDoubleClick += (_, _) => openSettings();
        _icon.TrayRightMouseUp += (_, _) => ShowMenu();

        Strings.LanguageChanged += ApplyStrings;
        ApplyStrings();
    }

    // A tray menu needs a foreground window of ours to hang from; without one, Windows 11 closes it together
    // with the hidden-icons flyout a fraction of a second after it opens.
    private void ShowMenu()
    {
        _owner ??= new Window
        {
            Width = 1, Height = 1, WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = System.Windows.Media.Brushes.Transparent,
            ShowInTaskbar = false, Topmost = true, Left = -10000, Top = -10000,
        };
        _owner.Show();
        SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(_owner).Handle);
        _menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        _menu.PlacementTarget = _owner;
        _menu.Closed -= HideOwner;
        _menu.Closed += HideOwner;
        _menu.IsOpen = true;
    }

    private void HideOwner(object sender, RoutedEventArgs e) => _owner?.Hide();

    private void ApplyStrings()
    {
        _settings.Header = Strings.T("settings");
        _exit.Header = Strings.T("exit");
    }

    public void Dispose() => _icon.Dispose();
}
