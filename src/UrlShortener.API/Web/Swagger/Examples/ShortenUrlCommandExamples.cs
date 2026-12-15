namespace UrlShortener.Web.Swagger.Examples;

using Application.Features.ShortUrls.Shorten;
using Swashbuckle.AspNetCore.Filters;

// The first one is what "Try it out" starts with: it can be sent again and again, unlike an alias.
public sealed class ShortenUrlCommandExamples(TimeProvider timeProvider) : IMultipleExamplesProvider<ShortenUrlCommand>
{
    internal const string OriginalUrl = "https://example.com/blog/2026/12/how-we-cut-our-cloud-bill-in-half?utm_source=newsletter";

    public IEnumerable<SwaggerExample<ShortenUrlCommand>> GetExamples()
    {
        yield return SwaggerExample.Create(
            "Generated code",
            "A random 7-character code.",
            new ShortenUrlCommand { OriginalUrl = OriginalUrl });

        yield return SwaggerExample.Create(
            "Custom alias",
            "Your own code; 409 Conflict once it is taken.",
            new ShortenUrlCommand { OriginalUrl = OriginalUrl, Alias = "cloud-bill" });

        yield return SwaggerExample.Create(
            "Expiring",
            "Redirects for 30 days, then answers 410 Gone.",
            new ShortenUrlCommand { OriginalUrl = OriginalUrl, ExpiresAt = MidnightInThirtyDays() });
    }

    private DateTimeOffset MidnightInThirtyDays()
    {
        var now = timeProvider.GetUtcNow();
        var utcNow = now.UtcDateTime;
        var today = utcNow.Date;

        return new DateTimeOffset(today.AddDays(30), TimeSpan.Zero);
    }
}
