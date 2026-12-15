namespace UrlShortener.Application.Features.ShortUrls;

using Common.Caching;
using Common.Exceptions;
using Dapper;
using Microsoft.Extensions.Caching.Hybrid;
using System.Data.Common;

internal sealed class ShortUrlReader(HybridCache cache, DbDataSource dataSource)
{
    // A short URL never changes, so it can stay cached for long. Its expiry is checked against the current time
    // on every read, so an entry outliving the short URL's expiry does no harm.
    private static readonly HybridCacheEntryOptions CacheOptions = new()
    {
        Expiration = TimeSpan.FromHours(1),
        LocalCacheExpiration = TimeSpan.FromMinutes(10)
    };

    private const string Sql = """
        SELECT code, original_url AS originalurl, created_at AS createdat, expires_at AS expiresat
        FROM short_urls
        WHERE code = @code
        """;

    public async Task<CachedShortUrl> GetAsync(string code, CancellationToken cancellationToken) => await cache.GetOrCreateAsync(
        ShortUrlCacheKeys.ByCode(code),
        (code, dataSource),
        static async (state, ct) => await LoadAsync(state.dataSource, state.code, ct),
        CacheOptions,
        cancellationToken: cancellationToken);

    // Throws instead of returning null so an unknown code is never cached: an alias that someone
    // looked up before it existed works the moment it is created.
    private static async Task<CachedShortUrl> LoadAsync(DbDataSource dataSource, string code, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<Row>(new CommandDefinition(Sql, new { code }, cancellationToken: cancellationToken))
            ?? throw new ShortUrlNotFoundException(code);

        return new CachedShortUrl(row.Code, row.OriginalUrl, AsUtc(row.CreatedAt), row.ExpiresAt is { } expiresAt ? AsUtc(expiresAt) : null);
    }

    // Npgsql reads timestamptz as a UTC DateTime, which Dapper can't map to a DateTimeOffset.
    private static DateTimeOffset AsUtc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private sealed class Row
    {
        public string Code { get; set; }

        public string OriginalUrl { get; set; }

        public DateTime CreatedAt { get; set; }

        public DateTime? ExpiresAt { get; set; }
    }
}

internal sealed record CachedShortUrl(string Code, string OriginalUrl, DateTimeOffset CreatedAt, DateTimeOffset? ExpiresAt)
{
    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAt;
}