using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;

namespace ClaudeUsageWidget.Shell;

// Decides whether the taskbar looks light or dark from its actual pixels, not from the Windows theme:
// tools like Windhawk can make the taskbar transparent or any colour while the system theme stays the same.
public static class TaskbarTheme
{
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);

    public static double Luminance(double r, double g, double b) => (0.2126 * r + 0.7152 * g + 0.0722 * b) / 255.0;

    // Hysteresis: a mid-grey, or a wallpaper changing under a transparent taskbar, must not make the text flicker.
    public static bool IsLight(double luminance, bool currentlyLight) =>
        luminance > 0.62 || (luminance >= 0.42 && currentlyLight);

    // Average luminance of a small screen area (it only reads pixels, nothing is stored); null if it can't be read.
    public static double? SampleLuminance(Rectangle area)
    {
        if (area.X < 0 || area.Y < 0 || area.Right > GetSystemMetrics(0) || area.Bottom > GetSystemMetrics(1)) return null;
        try
        {
            using var bmp = new Bitmap(area.Width, area.Height);
            using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(area.Location, Point.Empty, area.Size);
            double r = 0, gr = 0, b = 0;
            for (var y = 0; y < bmp.Height; y++)
                for (var x = 0; x < bmp.Width; x++) { var c = bmp.GetPixel(x, y); r += c.R; gr += c.G; b += c.B; }
            var n = bmp.Width * bmp.Height;
            return Luminance(r / n, gr / n, b / n);
        }
        catch (Exception e) when (e is Win32Exception or ArgumentException or ExternalException) { return null; }
    }
}
