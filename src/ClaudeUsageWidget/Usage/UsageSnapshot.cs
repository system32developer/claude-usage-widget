namespace ClaudeUsageWidget.Usage;

public record UsageSnapshot(
    double? SessionPercent,
    double? WeeklyPercent,
    DateTimeOffset? SessionResetsAt,
    DateTimeOffset? WeeklyResetsAt);

public class UsageAuthException : Exception
{
    public UsageAuthException() : base("Usage request was unauthorized.") { }
}

public class UsageRateLimitException(TimeSpan retryAfter) : Exception("Usage request was rate limited.")
{
    public TimeSpan RetryAfter { get; } = retryAfter;
}
