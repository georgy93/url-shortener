namespace UrlShortener.Application.Common.Settings;

using Domain.ShortUrls;

public sealed record ShortUrlSettings
{
    public const string SectionName = "ShortUrls";

    public Uri BaseUrl { get; init; }

    public int CodeLength { get; init; } = 7;

    public string Host => BaseUrl.IdnHost;

    public string LinkTo(string code) => $"{BaseUrl.GetLeftPart(UriPartial.Authority)}/{code}";

    internal bool IsValid =>
        BaseUrl is { IsAbsoluteUri: true, AbsolutePath: "/", Query: "" } && ShortUrl.IsSupported(BaseUrl) &&
        CodeLength is >= ShortCode.MinLength and <= ShortCode.MaxLength;
}
