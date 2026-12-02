using System.IO;
using System.Net.Http;

namespace ClaudeUsageWidget.Usage;

public record UsageState(UsageSnapshot? Snapshot, bool Stale);

public sealed class UsageService : IDisposable
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private readonly UsageClient _client;

    public UsageService() => _client = new UsageClient(_http);

    public bool RenewToken { get; set; } = true;
    private readonly RefreshScheduler _scheduler = new(() => DateTimeOffset.UtcNow, TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(60));
        private FileSystemWatcher? _watcher;
    private Timer? _timer;
    private volatile bool _changed;
    private int _busy;
    private UsageSnapshot? _last;
    private int _throttled;
    private DateTimeOffset _lastOk = DateTimeOffset.MinValue;
    private DateTimeOffset _backoffUntil = DateTimeOffset.MinValue;
    private static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(5);

    public event Action<UsageState>? Changed;
    public UsageState? Latest { get; private set; }

    private void Publish(UsageState state)
    {
        Latest = state;
        Changed?.Invoke(state);
    }

    public void Start()
    {
        if (UsageCache.Load(UsageCache.DefaultPath) is { } cached)
        {
            _last = cached.Snapshot;
            _lastOk = cached.SavedAt;
            Publish(new UsageState(_last, UsageCache.IsOld(cached, DateTimeOffset.UtcNow)));
        }
        TryWatch();
        _timer = new Timer(_ => Tick(), null, TimeSpan.Zero, TimeSpan.FromSeconds(1));
    }

    // The projects folder may not exist yet (Claude Code never used); retried on every refresh.
    private void TryWatch()
    {
        if (_watcher is not null || !Directory.Exists(ClaudePaths.Projects)) return;
        _watcher = new FileSystemWatcher(ClaudePaths.Projects, "*.jsonl") { IncludeSubdirectories = true, EnableRaisingEvents = true };
        _watcher.Changed += (_, _) => _changed = true;
        _watcher.Created += (_, _) => _changed = true;
    }

    private async void Tick()
    {
        var changed = _changed;
        _changed = false;
        if (DateTimeOffset.UtcNow < _backoffUntil) return;
        if (!_scheduler.ShouldRefresh(changed) || Interlocked.Exchange(ref _busy, 1) == 1) return;
        TryWatch();
        try
        {
            if (RenewToken) await TokenRefresher.RefreshIfExpiredAsync(_http, ClaudePaths.Credentials, DateTimeOffset.UtcNow);
            var token = CredentialsReader.ReadAccessToken(ClaudePaths.Credentials);
            if (token is null) { Publish(new UsageState(_last, true)); return; }
            _last = await _client.GetAsync(token);
            _lastOk = DateTimeOffset.UtcNow;
            _throttled = 0;
            UsageCache.Save(UsageCache.DefaultPath, _last, _lastOk);
            Publish(new UsageState(_last, false));
        }
        catch (UsageRateLimitException e)
        {
            // The server sometimes sends Retry-After: 0 and keeps refusing; wait 30 s, 60 s, 120 s... (max 5 min), at least Retry-After.
            var wait = TimeSpan.FromSeconds(Math.Min(300, 30 * Math.Pow(2, Math.Min(_throttled++, 4))));
            _backoffUntil = DateTimeOffset.UtcNow + (wait > e.RetryAfter ? wait : e.RetryAfter) + TimeSpan.FromSeconds(2);
            Publish(new UsageState(_last, DateTimeOffset.UtcNow - _lastOk > StaleAfter));
        }
        catch (Exception)
        {
            Publish(new UsageState(_last, true));
        }
        finally { Interlocked.Exchange(ref _busy, 0); }
    }

    public void Dispose() { _timer?.Dispose(); _watcher?.Dispose(); }
}
