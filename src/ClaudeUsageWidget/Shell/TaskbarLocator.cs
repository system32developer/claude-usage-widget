using System.Runtime.InteropServices;
using System.Windows;

namespace ClaudeUsageWidget.Shell;

public static class TaskbarLocator
{
    private const double Margin = 8;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string cls, string? title);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
    private struct RECT { public int Left, Top, Right, Bottom; }

    public static Rect GetTaskbarRect()
    {
        var h = FindWindow("Shell_TrayWnd", null);
        if (h == IntPtr.Zero || !GetWindowRect(h, out var r))
            return new Rect(0, SystemParameters.PrimaryScreenHeight - 48, SystemParameters.PrimaryScreenWidth, 48);
        return new Rect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
    }

    // Bottom-left of the taskbar; on a vertical taskbar, its bottom-left corner.
    public static Point WidgetOrigin(Rect taskbar, Size widget)
    {
        if (taskbar.Width >= taskbar.Height)
            return new Point(taskbar.Left + Margin, taskbar.Top + (taskbar.Height - widget.Height) / 2);
        return new Point(taskbar.Left, taskbar.Bottom - widget.Height - Margin);
    }
}
