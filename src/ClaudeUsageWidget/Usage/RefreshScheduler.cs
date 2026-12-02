namespace ClaudeUsageWidget.Usage;

public class RefreshScheduler(Func<DateTimeOffset> now, TimeSpan minGap, TimeSpan idle)
{
    private DateTimeOffset? _last;
    private bool _pending;

    public bool ShouldRefresh(bool fileChanged)
    {
        _pending |= fileChanged;
        var t = now();
        var due = _last is null
            || (_pending && t - _last >= minGap)
            || t - _last >= idle;
        if (!due) return false;
        _last = t;
        _pending = false;
        return true;
    }
}
