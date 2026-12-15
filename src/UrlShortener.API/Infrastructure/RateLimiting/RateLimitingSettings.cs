namespace UrlShortener.Infrastructure.RateLimiting;

internal sealed record RateLimitingSettings
{
    public const string SectionName = "RateLimiting";

    public RateLimitStore Store { get; init; } = RateLimitStore.Redis;

    public string KeyPrefix { get; init; } = "url-shortener";

    /// <summary>Across every endpoint, redirects included.</summary>
    public FixedWindowSettings GlobalPerIp { get; init; } = new();

    /// <summary>On top of the global limit: creating short URLs is what spammers abuse.</summary>
    public FixedWindowSettings Shortening { get; init; } = new();

    public bool IsValid => GlobalPerIp.IsValid && Shortening.IsValid;
}

internal sealed record FixedWindowSettings
{
    public int PermitLimit { get; init; }

    public TimeSpan Window { get; init; }

    public bool IsValid => PermitLimit > 0 && Window > TimeSpan.Zero;
}

internal enum RateLimitStore
{
    Redis,
    InMemory
}
