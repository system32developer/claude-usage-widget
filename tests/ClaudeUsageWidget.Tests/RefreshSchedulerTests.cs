using ClaudeUsageWidget.Usage;

namespace ClaudeUsageWidget.Tests;

public class RefreshSchedulerTests
{
    private static (RefreshScheduler s, Action<int> advance) Make()
    {
        var t = DateTimeOffset.UnixEpoch;
        return (new RefreshScheduler(() => t, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(60)), sec => t = t.AddSeconds(sec));
    }

    [Fact]
    public void File_change_refreshes_when_gap_elapsed()
    {
        var (s, adv) = Make();
        Assert.True(s.ShouldRefresh(false));
        adv(6);
        Assert.True(s.ShouldRefresh(true));
    }

    [Fact]
    public void File_change_within_5s_is_throttled_then_fires()
    {
        var (s, adv) = Make();
        s.ShouldRefresh(false);
        adv(2);
        Assert.False(s.ShouldRefresh(true));
        adv(4);
        Assert.True(s.ShouldRefresh(false));
    }

    [Fact]
    public void Idle_refresh_after_60s()
    {
        var (s, adv) = Make();
        s.ShouldRefresh(false);
        adv(61);
        Assert.True(s.ShouldRefresh(false));
    }

    [Fact]
    public void No_refresh_before_idle_and_without_change()
    {
        var (s, adv) = Make();
        s.ShouldRefresh(false);
        adv(30);
        Assert.False(s.ShouldRefresh(false));
    }
}
