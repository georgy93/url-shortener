namespace UrlShortener.Infrastructure.RateLimiting;

using System.Collections.Concurrent;

/// <summary>A count per key for this instance only.</summary>
internal sealed class InMemoryFixedWindowCounter(TimeProvider timeProvider) : IFixedWindowCounter
{
    private const int SweepEveryCalls = 1024;

    private readonly ConcurrentDictionary<string, Window> _windows = new();
    private long _calls;

    public ValueTask<FixedWindowCount> IncrementAsync(string key, int permits, TimeSpan window, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        if (Interlocked.Increment(ref _calls) % SweepEveryCalls == 0)
            RemoveExpiredWindows(now);

        var current = _windows.GetOrAdd(key, _ => new Window());

        lock (current)
        {
            if (now >= current.EndsAt)
            {
                current.Count = 0;
                current.EndsAt = now + window;
            }

            current.Count += permits;

            return ValueTask.FromResult(new FixedWindowCount(current.Count, current.EndsAt - now));
        }
    }

    private void RemoveExpiredWindows(DateTimeOffset now)
    {
        foreach (var (key, window) in _windows)
        {
            lock (window)
            {
                if (now >= window.EndsAt)
                    _windows.TryRemove(KeyValuePair.Create(key, window));
            }
        }
    }

    private sealed class Window
    {
        public long Count { get; set; }

        public DateTimeOffset EndsAt { get; set; }
    }
}
