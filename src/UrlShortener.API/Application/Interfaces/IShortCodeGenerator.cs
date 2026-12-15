namespace UrlShortener.Application.Interfaces;

using Domain.ShortUrls;

public interface IShortCodeGenerator
{
    ShortCode NewCode();
}