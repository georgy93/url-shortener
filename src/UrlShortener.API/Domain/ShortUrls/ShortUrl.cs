namespace UrlShortener.Domain.ShortUrls;

public sealed class ShortUrl
{
    public const int MaxUrlLength = 2048;

    private ShortUrl()
    { }

    public ShortCode Code { get; private init; }

    public string OriginalUrl { get; private init; }

    public DateTimeOffset CreatedAt { get; private init; }

    public DateTimeOffset? ExpiresAt { get; private init; }

    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAt;

    public static ShortUrl Create(ShortCode code, Uri originalUrl, DateTimeOffset createdAt, DateTimeOffset? expiresAt)
    {
        ArgumentNullException.ThrowIfNull(code.Value, nameof(code));
        ArgumentNullException.ThrowIfNull(originalUrl);

        if (!IsSupported(originalUrl))
            throw new ArgumentException($"'{originalUrl}' is not an absolute http(s) URL without credentials.", nameof(originalUrl));

        var created = ToStoredPrecision(createdAt);
        var expires = expiresAt is { } value ? ToStoredPrecision(value) : (DateTimeOffset?)null;

        if (expires <= created)
            throw new ArgumentOutOfRangeException(nameof(expiresAt), expiresAt, "A short URL must expire after it is created.");

        return new ShortUrl
        {
            Code = code,
            OriginalUrl = ToAscii(originalUrl),
            CreatedAt = created,
            ExpiresAt = expires
        };
    }

    /// <summary>
    /// Web pages only. No user info either: "https://bank.example@evil.example" reads like the bank's site but goes to evil.example.
    /// </summary>
    public static bool IsSupported(Uri url) =>
        url is { IsAbsoluteUri: true, UserInfo: "" } && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp);

    // AbsoluteUri percent-encodes the path and query but keeps an international host as Unicode,
    // which Kestrel refuses in the Location header; IdnHost is its punycode form.
    private static string ToAscii(Uri url)
    {
        var host = url.Host;

        if (host.All(char.IsAscii))
            return url.AbsoluteUri;

        var builder = new UriBuilder(url) { Host = url.IdnHost };
        var asciiUrl = builder.Uri;

        return asciiUrl.AbsoluteUri;
    }

    // UTC because Postgres stores timestamptz in UTC; whole microseconds because that is all it keeps,
    // so the times returned on creation match the ones read back later.
    private static DateTimeOffset ToStoredPrecision(DateTimeOffset value)
    {
        var utc = value.ToUniversalTime();

        return new DateTimeOffset(utc.Ticks - utc.Ticks % (TimeSpan.TicksPerMillisecond / 1000), TimeSpan.Zero);
    }
}