using System.Windows;
using ClaudeUsageWidget.Shell;

namespace ClaudeUsageWidget.Tests;

public class TaskbarLocatorTests
{
    [Fact]
    public void Bottom_taskbar_puts_widget_bottom_left_centered()
    {
        var p = TaskbarLocator.WidgetOrigin(new Rect(0, 1032, 1920, 48), new Size(190, 40));
        Assert.Equal(new Point(8, 1036), p);
    }

    [Fact]
    public void Left_taskbar_keeps_widget_at_bottom_left_corner()
    {
        var p = TaskbarLocator.WidgetOrigin(new Rect(0, 0, 48, 1080), new Size(190, 40));
        Assert.Equal(new Point(0, 1032), p);
    }
}
