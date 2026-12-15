namespace UrlShortener.Application.Common.Exceptions;

using Domain.Exceptions;

internal sealed class ShortUrlNotFoundException(string code) : BusinessException($"Short URL '{code}' was not found.")
{
    public override int HttpStatusCode => StatusCodes.Status404NotFound;
}