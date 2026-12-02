using Microsoft.Win32;

namespace ClaudeUsageWidget.Shell;

public class Autostart(string runKeyPath, string exePath)
{
    public const string DefaultRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "ClaudeUsageWidget";

    public bool IsEnabled
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(runKeyPath);
            return k?.GetValue(ValueName) is string;
        }
    }

    public void Set(bool enabled)
    {
        using var k = Registry.CurrentUser.CreateSubKey(runKeyPath);
        if (enabled) k.SetValue(ValueName, $"\"{exePath}\"");
        else k.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
