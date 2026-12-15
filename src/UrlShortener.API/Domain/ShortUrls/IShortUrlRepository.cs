namespace UrlShortener.Domain.ShortUrls;

public interface IShortUrlRepository
{
    Task<bool> TryAddAsync(ShortUrl shortUrl, CancellationToken cancellationToken);
}