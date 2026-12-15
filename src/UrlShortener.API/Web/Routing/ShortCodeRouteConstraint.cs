namespace UrlShortener.Web.Routing;

using Domain.ShortUrls;
using Microsoft.AspNetCore.Routing;

/// <summary>
/// Matches only what could be a short code, so /favicon.ico, /robots.txt and the like are a plain 404
/// without reaching the cache or the database.
/// </summary>
internal sealed class ShortCodeRouteConstraint : IRouteConstraint
{
    public const string Name = "shortcode";

    public bool Match(HttpContext httpContext, IRouter route, string routeKey, RouteValueDictionary values, RouteDirection routeDirection) =>
        values.TryGetValue(routeKey, out var value) && value is string code && ShortCode.IsValid(code);
}