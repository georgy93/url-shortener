namespace UrlShortener.Infrastructure.RateLimiting;

using System.Globalization;

/// <summary>The RateLimit-Policy and RateLimit fields of draft-ietf-httpapi-ratelimit-headers-12.</summary>
public static class RateLimitHeaders
{
    public const string Policy = "RateLimit-Policy";
    public const string RateLimit = "RateLimit";

    internal static void Write(HttpResponse response, string policyName, int quota, TimeSpan window, long available, TimeSpan resetAfter)
    {
        var headers = response.Headers;

        headers.Append(Policy, string.Create(CultureInfo.InvariantCulture, $"\"{policyName}\";q={quota};w={ToSeconds(window)}"));
        headers.Append(RateLimit, string.Create(CultureInfo.InvariantCulture, $"\"{policyName}\";a={available};w={ToSeconds(resetAfter)}"));
    }

    internal static long ToSeconds(TimeSpan value) => (long)Math.Ceiling(value.TotalSeconds);
}
