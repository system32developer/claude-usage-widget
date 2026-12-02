using ClaudeUsageWidget.Localization;
using ClaudeUsageWidget.Settings;
using Wpf.Ui.Controls;

namespace ClaudeUsageWidget;

// Shown once, on first run. English is preselected; closing the window keeps the selection.
public partial class LanguageDialog : FluentWindow
{
    public LanguageDialog(SettingsStore store)
    {
        InitializeComponent();
        var languages = Strings.Available();
        LanguageBox.ItemsSource = languages.Select(l => l.Name).ToList();
        LanguageBox.SelectedIndex = Math.Max(0, languages.ToList().FindIndex(l => l.Code == "en"));
        Ok.Click += (_, _) => Close();
        Closed += (_, _) => store.Update(s => s.Language = languages[Math.Max(0, LanguageBox.SelectedIndex)].Code);
    }
}
