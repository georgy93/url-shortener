namespace UrlShortener.Application.Features.ShortUrls.GetByCode;

using Common.Dtos;
using Common.Settings;
using MediatR;

public sealed record GetShortUrlQuery(string Code) : IRequest<ShortUrlDto>
{
    internal sealed class GetShortUrlQueryHandler(ShortUrlReader reader, IOptions<ShortUrlSettings> settings) : IRequestHandler<GetShortUrlQuery, ShortUrlDto>
    {
        private readonly ShortUrlSettings _settings = settings.Value;

        public async Task<ShortUrlDto> Handle(GetShortUrlQuery request, CancellationToken cancellationToken)
        {
            var shortUrl = await reader.GetAsync(request.Code, cancellationToken);

            return new ShortUrlDto
            {
                Code = shortUrl.Code,
                ShortUrl = _settings.LinkTo(shortUrl.Code),
                OriginalUrl = shortUrl.OriginalUrl,
                CreatedAt = shortUrl.CreatedAt,
                ExpiresAt = shortUrl.ExpiresAt
            };
        }
    }
}
