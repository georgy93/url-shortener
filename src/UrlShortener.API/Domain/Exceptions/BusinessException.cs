namespace UrlShortener.Domain.Exceptions;

public abstract class BusinessException(string message) : ApplicationException(message)
{
    public virtual int HttpStatusCode => StatusCodes.Status422UnprocessableEntity;
}
