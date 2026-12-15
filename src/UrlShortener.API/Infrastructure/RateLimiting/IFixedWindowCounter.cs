namespace UrlShortener.Infrastructure.RateLimiting;

internal interface IFixedWindowCounter
{
    /// <summary>Adds <paramref name="permits"/> to the key's current window, starting a new window when there is none.</summary>
    ValueTask<FixedWindowCount> IncrementAsync(string key, int permits, TimeSpan window, CancellationToken cancellationToken);
}

internal readonly record struct FixedWindowCount(long Count, TimeSpan ResetAfter);
