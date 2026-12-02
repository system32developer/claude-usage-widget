namespace ClaudeUsageWidget;

public static class ResetFormat
{
    // "2 d 5 h", "1 h 30 min" or "12 min"; unit labels come from the current language.
    public static string Remaining(TimeSpan t, Func<string, string> tr)
    {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        if (t.TotalDays >= 1) return $"{(int)t.TotalDays} {tr("unit_d")} {t.Hours} {tr("unit_h")}";
        if (t.TotalHours >= 1) return $"{(int)t.TotalHours} {tr("unit_h")} {t.Minutes} {tr("unit_m")}";
        return $"{Math.Max(1, (int)Math.Ceiling(t.TotalMinutes))} {tr("unit_m")}";
    }
}
