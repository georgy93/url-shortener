namespace UrlShortener.IntegrationTests;

using Application.Common.Dtos;
using Application.Features.ShortUrls.Shorten;
using Configuration;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Xunit;

// Generated codes are random, so a collision is staged here by scripting which codes come out.
[Collection<ShortCodeCollisionsCollection>]
public class ShortCodeCollisionTests(ScriptedCodesTestHost host) : IntegrationTest(host)
{
    private readonly ScriptedShortCodeGenerator _codes = host.Codes;

    [Fact]
    public async Task A_Generated_Code_That_Is_Taken_Is_Replaced_By_Another()
    {
        // Arrange
        _codes.Script("Dup1234", "Dup1234", "New5678");

        // Act
        var first = await ShortenUrlAsync("https://example.com/first");
        var second = await ShortenUrlAsync("https://example.com/second");
        var firstRedirect = await FollowAsync(first.ShortUrl);
        var secondRedirect = await FollowAsync(second.ShortUrl);

        // Assert
        Assert.Equal("Dup1234", first.Code);
        Assert.Equal("New5678", second.Code);
        Assert.Equal("https://example.com/first", LocationOf(firstRedirect));
        Assert.Equal("https://example.com/second", LocationOf(secondRedirect));
        Assert.Equal(0, _codes.Remaining);
    }

    [Fact]
    public async Task Instances_That_Generate_The_Same_Code_At_Once_Each_End_Up_With_Their_Own()
    {
        // Arrange
        _codes.Script("Same777", "Same777", "Other88");

        await using var otherInstance = TestHost.CreateAnotherInstance();
        using var otherClient = CreateClient(otherInstance);

        // Act
        var shortenings = await Task.WhenAll(
            ShortenAsync(new ShortenUrlCommand { OriginalUrl = "https://example.com/from-this-instance" }),
            ShortenAsync(new ShortenUrlCommand { OriginalUrl = "https://example.com/from-the-other-instance" }, otherClient));

        // Assert
        Assert.All(shortenings, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));

        var created = await Task.WhenAll(shortenings.Select(ReadAsync<ShortUrlDto>));
        var codes = created.Select(shortUrl => shortUrl.Code);

        Assert.Equal(["Other88", "Same777"], codes.Order());

        foreach (var shortUrl in created)
        {
            var redirect = await FollowAsync(shortUrl.ShortUrl);

            Assert.Equal(shortUrl.OriginalUrl, LocationOf(redirect));
        }
    }

    [Fact]
    public async Task An_Alias_That_A_Generated_Code_Already_Took_Returns_Conflict()
    {
        // Arrange
        _codes.Script("Gen4567");
        await ShortenUrlAsync("https://example.com/generated");

        // Act
        var response = await ShortenAsync(new ShortenUrlCommand { OriginalUrl = "https://example.com/alias", Alias = "Gen4567" });
        var redirect = await FollowAsync($"{TestHost.ShortUrlsBaseUrl}/Gen4567");

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("https://example.com/generated", LocationOf(redirect));
    }

    [Fact]
    public async Task Shortening_Gives_Up_When_Every_Attempt_Draws_A_Taken_Code()
    {
        // Arrange
        await ShortenUrlAsync("https://example.com/taken", alias: "Busy123");
        var takenCodes = Enumerable.Repeat("Busy123", ShortenUrlCommand.ShortenUrlCommandHandler.MaxGeneratedCodeAttempts + 1);
        _codes.Script([.. takenCodes]);

        // Act
        var response = await ShortenAsync(new ShortenUrlCommand { OriginalUrl = "https://example.com/unlucky" });

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(1, _codes.Remaining);
    }
}
