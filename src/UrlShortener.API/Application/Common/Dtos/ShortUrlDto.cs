namespace UrlShortener.Application.Common.Dtos;

public sealed record ShortUrlDto
{
    public string Code { get; init; }

    public string ShortUrl { get; init; }

    public string OriginalUrl { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>From this moment on the short URL no longer redirects; null when it never expires.</summary>
    public DateTimeOffset? ExpiresAt { get; init; }
}