namespace UrlShortener.Application.Common.Exceptions;

using Domain.Exceptions;

internal sealed class ShortCodeTakenException(string code) : BusinessException($"The alias '{code}' is already taken.")
{
    public override int HttpStatusCode => StatusCodes.Status409Conflict;
}