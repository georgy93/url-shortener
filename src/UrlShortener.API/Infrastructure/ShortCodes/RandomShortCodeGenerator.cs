namespace UrlShortener.Infrastructure.ShortCodes;

using Application.Common.Settings;
using Application.Interfaces;
using Domain.ShortUrls;
using System.Security.Cryptography;

// Random rather than a counter in base62, so codes can't be guessed from one another: owning one short URL
// tells nothing about the others. GetString draws uniformly, without modulo bias.
internal sealed class RandomShortCodeGenerator(IOptions<ShortUrlSettings> settings) : IShortCodeGenerator
{
    private readonly ShortUrlSettings _settings = settings.Value;

    public ShortCode NewCode()
    {
        string code;

        do
        {
            code = RandomNumberGenerator.GetString(ShortCode.Base62Alphabet, _settings.CodeLength);
        }
        while (ShortCode.IsReserved(code));

        return ShortCode.Create(code);
    }
}