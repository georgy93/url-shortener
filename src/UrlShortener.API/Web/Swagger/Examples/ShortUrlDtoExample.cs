namespace UrlShortener.Web.Swagger.Examples;

using Application.Common.Dtos;
using Application.Common.Settings;
using Swashbuckle.AspNetCore.Filters;

public sealed class ShortUrlDtoExample(TimeProvider timeProvider, IOptions<ShortUrlSettings> settings) : IExamplesProvider<ShortUrlDto>
{
    private const string Code = "aB3xY9z";

    private readonly ShortUrlSettings _settings = settings.Value;

    public ShortUrlDto GetExamples()
    {
        var now = timeProvider.GetUtcNow();

        return new ShortUrlDto
        {
            Code = Code,
            ShortUrl = _settings.LinkTo(Code),
            OriginalUrl = ShortenUrlCommandExamples.OriginalUrl,
            CreatedAt = now,
            ExpiresAt = null
        };
    }
}
