namespace UrlShortener.Application.Features.ShortUrls.Shorten;

using Common;
using Common.Settings;
using Domain.ShortUrls;
using FluentValidation;

public sealed class ShortenUrlCommandValidator : BaseValidator<ShortenUrlCommand>
{
    public ShortenUrlCommandValidator(TimeProvider timeProvider, IOptions<ShortUrlSettings> settings)
    {
        var shortUrlSettings = settings.Value;
        var shortUrlsHost = shortUrlSettings.Host;

        RuleFor(x => x.OriginalUrl)
            .NotEmpty()
            .MaximumLength(ShortUrl.MaxUrlLength)
            .Must(url => Uri.TryCreate(url, UriKind.Absolute, out var uri) && ShortUrl.IsSupported(uri))
                .WithMessage("'{PropertyName}' must be an absolute http or https URL without a user name or password.")
            // Any address on the short URL host, on any port or scheme, would redirect back here, possibly forever.
            .Must(url => !IsOnHost(url, shortUrlsHost))
                .WithMessage($"'{{PropertyName}}' must not point to this URL shortener ({shortUrlsHost}).");

        RuleFor(x => x.Alias)
            .Must(ShortCode.HasValidFormat)
                .WithMessage($"'{{PropertyName}}' must be {ShortCode.MinLength} to {ShortCode.MaxLength} letters, digits, '-' or '_'.")
            .Must(alias => !ShortCode.IsReserved(alias))
                .WithMessage("'{PropertyValue}' is reserved.")
            .When(x => x.Alias is not null);

        RuleFor(x => x.ExpiresAt)
            .Must(expiresAt => expiresAt > timeProvider.GetUtcNow())
                .WithMessage("'{PropertyName}' must be in the future.")
            .When(x => x.ExpiresAt is not null);
    }

    private static bool IsOnHost(string url, string host)
    {
        var uri = new Uri(url);

        return string.Equals(uri.IdnHost, host, StringComparison.OrdinalIgnoreCase);
    }
}
