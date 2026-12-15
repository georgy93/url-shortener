namespace UrlShortener.Application.Features.ShortUrls.Resolve;

using Common.Exceptions;
using MediatR;

public sealed record ResolveShortUrlQuery(string Code) : IRequest<string>
{
    internal sealed class ResolveShortUrlQueryHandler(ShortUrlReader reader, TimeProvider timeProvider) : IRequestHandler<ResolveShortUrlQuery, string>
    {
        public async Task<string> Handle(ResolveShortUrlQuery request, CancellationToken cancellationToken)
        {
            var shortUrl = await reader.GetAsync(request.Code, cancellationToken);
            var now = timeProvider.GetUtcNow();

            return shortUrl.IsExpired(now)
                ? throw new ShortUrlExpiredException(request.Code)
                : shortUrl.OriginalUrl;
        }
    }
}
