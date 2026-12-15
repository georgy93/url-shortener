namespace UrlShortener.Application.Common.Caching;

internal static class ShortUrlCacheKeys
{
    public static string ByCode(string code) => $"short-url:{code}";
}