namespace UrlShortener.Application.Features.ShortUrls.Shorten;

using Common.Dtos;
using Common.Exceptions;
using Common.Logging;
using Common.Settings;
using Domain.ShortUrls;
using Interfaces;
using MediatR;

public sealed record ShortenUrlCommand : IRequest<ShortUrlDto>
{
    /// <summary>Absolute http or https URL, at most 2048 characters.</summary>
    public string OriginalUrl { get; init; }

    /// <summary>Optional code of your choosing instead of a generated one: 3 to 32 letters, digits, '-' or '_'. Case-sensitive.</summary>
    public string Alias { get; init; }

    /// <summary>Optional; from this moment on the short URL no longer redirects.</summary>
    public DateTimeOffset? ExpiresAt { get; init; }

    internal sealed class ShortenUrlCommandHandler(
        IShortUrlRepository repository,
        IShortCodeGenerator codeGenerator,
        TimeProvider timeProvider,
        IOptions<ShortUrlSettings> settings,
        ILogger<ShortenUrlCommandHandler> logger) : IRequestHandler<ShortenUrlCommand, ShortUrlDto>
    {
        // A random 7-character code is taken by chance about once in 3,500 tries even with a billion
        // short URLs stored, so five taken in a row means something is wrong rather than unlucky.
        internal const int MaxGeneratedCodeAttempts = 5;

        private readonly ShortUrlSettings _settings = settings.Value;

        public async Task<ShortUrlDto> Handle(ShortenUrlCommand request, CancellationToken cancellationToken)
        {
            var originalUrl = new Uri(request.OriginalUrl);
            var createdAt = timeProvider.GetUtcNow();

            var shortUrl = request.Alias is { } alias
                ? await AddWithAliasAsync(ShortCode.Create(alias), originalUrl, createdAt, request.ExpiresAt, cancellationToken)
                : await AddWithGeneratedCodeAsync(originalUrl, createdAt, request.ExpiresAt, cancellationToken);

            var code = shortUrl.Code;

            logger.LogShortUrlCreated(code.Value);

            return new ShortUrlDto
            {
                Code = code.Value,
                ShortUrl = _settings.LinkTo(code.Value),
                OriginalUrl = shortUrl.OriginalUrl,
                CreatedAt = shortUrl.CreatedAt,
                ExpiresAt = shortUrl.ExpiresAt
            };
        }

        private async Task<ShortUrl> AddWithAliasAsync(ShortCode alias, Uri originalUrl, DateTimeOffset createdAt, DateTimeOffset? expiresAt, CancellationToken cancellationToken)
        {
            var shortUrl = ShortUrl.Create(alias, originalUrl, createdAt, expiresAt);

            return await repository.TryAddAsync(shortUrl, cancellationToken)
                ? shortUrl
                : throw new ShortCodeTakenException(alias.Value);
        }

        private async Task<ShortUrl> AddWithGeneratedCodeAsync(Uri originalUrl, DateTimeOffset createdAt, DateTimeOffset? expiresAt, CancellationToken cancellationToken)
        {
            for (var attempt = 1; attempt <= MaxGeneratedCodeAttempts; attempt++)
            {
                var code = codeGenerator.NewCode();
                var shortUrl = ShortUrl.Create(code, originalUrl, createdAt, expiresAt);

                if (await repository.TryAddAsync(shortUrl, cancellationToken))
                    return shortUrl;

                logger.LogGeneratedCodeTaken(code.Value, attempt, MaxGeneratedCodeAttempts);
            }

            throw new InvalidOperationException($"All {MaxGeneratedCodeAttempts} generated codes were already taken.");
        }
    }
}