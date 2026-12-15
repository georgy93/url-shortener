namespace UrlShortener.UnitTests.Infrastructure;

using Microsoft.Extensions.Options;
using UrlShortener.Application.Common.Settings;
using UrlShortener.Infrastructure.ShortCodes;

public class RandomShortCodeGeneratorTests
{
    [Theory]
    [InlineData(7)]
    [InlineData(10)]
    public void Codes_Have_The_Configured_Length_Of_Base62_Characters(int length)
    {
        var generator = CreateGenerator(length);

        var codes = GenerateCodes(generator, 1_000);

        Assert.All(codes, code =>
        {
            Assert.Equal(length, code.Length);
            Assert.All(code, character => Assert.Contains(character, ShortCode.Base62Alphabet));
        });
    }

    [Fact]
    public void Every_Base62_Character_Is_Used()
    {
        var generator = CreateGenerator(7);

        // 70,000 draws: the chance that one of the 62 characters never comes up is below 10^-400.
        var codes = GenerateCodes(generator, 10_000);
        var used = codes.SelectMany(code => code).ToHashSet();

        Assert.Equal(ShortCode.Base62Alphabet.ToHashSet(), used);
    }

    [Fact]
    public void Codes_Do_Not_Repeat()
    {
        var generator = CreateGenerator(7);

        // Among 10,000 codes out of 62^7 a repeat has a chance of about 1 in 70,000.
        var codes = GenerateCodes(generator, 10_000);

        Assert.Equal(codes.Length, codes.Distinct().Count());
    }

    private static string[] GenerateCodes(RandomShortCodeGenerator generator, int count)
    {
        var codes = new string[count];

        for (var i = 0; i < count; i++)
        {
            var code = generator.NewCode();
            codes[i] = code.Value;
        }

        return codes;
    }

    private static RandomShortCodeGenerator CreateGenerator(int length)
    {
        var settings = new ShortUrlSettings { BaseUrl = new Uri("https://sho.rt"), CodeLength = length };

        return new RandomShortCodeGenerator(Options.Create(settings));
    }
}
