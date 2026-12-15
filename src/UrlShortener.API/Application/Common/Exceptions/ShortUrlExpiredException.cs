namespace UrlShortener.Application.Common.Exceptions;

using Domain.Exceptions;

internal sealed class ShortUrlExpiredException(string code) : BusinessException($"Short URL '{code}' has expired.")
{
    public override int HttpStatusCode => StatusCodes.Status410Gone;
}