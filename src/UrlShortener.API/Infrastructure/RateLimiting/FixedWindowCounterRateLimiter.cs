namespace UrlShortener.Infrastructure.RateLimiting;

using Logging;
using System.Diagnostics;
using System.Threading.RateLimiting;

/// <summary>
/// A fixed window whose count lives in an <see cref="IFixedWindowCounter"/>; with Redis, every instance of the API shares one budget per key.
/// Fails open: while the counter is unreachable, requests are let through rather than rejected.
/// </summary>
internal sealed class FixedWindowCounterRateLimiter(
    IFixedWindowCounter counter,
    FixedWindowRule rule,
    IHttpContextAccessor httpContextAccessor,
    ILogger logger) : RateLimiter
{
    private static readonly long FailureLogIntervalTicks = 30 * Stopwatch.Frequency;

    // Shared by all keys: one warning per interval while the counter is down, not one per request.
    private static long _nextFailureLogTimestamp;

    private long _lastAcquireTimestamp = Stopwatch.GetTimestamp();

    public override TimeSpan? IdleDuration => Stopwatch.GetElapsedTime(Interlocked.Read(ref _lastAcquireTimestamp));

    public override RateLimiterStatistics GetStatistics() => null;

    // The middleware tries this synchronous path first and falls back to AcquireAsync when it fails,
    // so failing here keeps the counter's round trip off the synchronous path.
    protected override RateLimitLease AttemptAcquireCore(int permitCount) => Lease.NotAcquired;

    protected override async ValueTask<RateLimitLease> AcquireAsyncCore(int permitCount, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(permitCount, rule.PermitLimit);

        Interlocked.Exchange(ref _lastAcquireTimestamp, Stopwatch.GetTimestamp());

        FixedWindowCount current;
        try
        {
            current = await counter.IncrementAsync(rule.Key, permitCount, rule.Window, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogFailure(ex);

            return Lease.Acquired;
        }

        var acquired = permitCount == 0 ? current.Count < rule.PermitLimit : current.Count <= rule.PermitLimit;

        if (httpContextAccessor.HttpContext is { } httpContext)
            WriteHeadersOnStarting(httpContext.Response, available: Math.Max(0, rule.PermitLimit - current.Count), current.ResetAfter);

        return acquired ? Lease.Acquired : new Lease(isAcquired: false, retryAfter: current.ResetAfter);
    }

    // The middleware doesn't hand the request to a limiter, hence the accessor. Written at response start because
    // the exception handler clears the headers before it writes an error response.
    private void WriteHeadersOnStarting(HttpResponse response, long available, TimeSpan resetAfter)
    {
        var countedAt = Stopwatch.GetTimestamp();

        response.OnStarting(() =>
        {
            var resetAfterNow = resetAfter - Stopwatch.GetElapsedTime(countedAt);

            RateLimitHeaders.Write(response, rule.Name, rule.PermitLimit, rule.Window, available, resetAfterNow > TimeSpan.Zero ? resetAfterNow : TimeSpan.Zero);

            return Task.CompletedTask;
        });
    }

    private void LogFailure(Exception exception)
    {
        var now = Stopwatch.GetTimestamp();
        var next = Interlocked.Read(ref _nextFailureLogTimestamp);

        if (now >= next && Interlocked.CompareExchange(ref _nextFailureLogTimestamp, now + FailureLogIntervalTicks, next) == next)
            logger.LogRateLimitStoreUnavailable(exception);
    }

    private sealed class Lease(bool isAcquired, TimeSpan? retryAfter = null) : RateLimitLease
    {
        public static readonly Lease Acquired = new(isAcquired: true);
        public static readonly Lease NotAcquired = new(isAcquired: false);

        public override bool IsAcquired => isAcquired;

        public override IEnumerable<string> MetadataNames => retryAfter is null ? [] : [MetadataName.RetryAfter.Name];

        public override bool TryGetMetadata(string metadataName, out object metadata)
        {
            if (retryAfter is not null && metadataName == MetadataName.RetryAfter.Name)
            {
                metadata = retryAfter.Value;
                return true;
            }

            metadata = null;
            return false;
        }
    }
}

/// <param name="Name">The policy name the RateLimit headers report this rule under.</param>
/// <param name="Key">The counter key; requests that share it share one budget.</param>
/// <param name="PermitLimit">The requests allowed per window.</param>
/// <param name="Window">How long a window lasts from its first request.</param>
internal sealed record FixedWindowRule(string Name, string Key, int PermitLimit, TimeSpan Window);
