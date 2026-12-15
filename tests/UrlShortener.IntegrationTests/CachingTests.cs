namespace UrlShortener.IntegrationTests;

using Configuration;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Xunit;

// Deleting a row behind the API's back tells an answer from the cache apart from one from Postgres.
[Collection<CachingCollection>]
public class CachingTests(TestHost host) : IntegrationTest(host)
{
    private const string OriginalUrl = "https://example.com/cached";

    [Fact]
    public async Task A_Short_Url_That_Was_Followed_Is_Served_From_The_Cache()
    {
        // Arrange
        var created = await ShortenUrlAsync(OriginalUrl);
        await FollowAsync(created.ShortUrl);
        await DeleteAllShortUrlsAsync();

        // Act
        var redirect = await FollowAsync(created.ShortUrl);
        var details = await GetDetailsAsync(created.Code);

        // Assert
        Assert.Equal(HttpStatusCode.Found, redirect.StatusCode);
        Assert.Equal(OriginalUrl, LocationOf(redirect));
        Assert.Equal(HttpStatusCode.OK, details.StatusCode);
    }

    [Fact]
    public async Task Another_Instance_Serves_A_Short_Url_From_Redis_Once_One_Instance_Cached_It()
    {
        // Arrange
        var created = await ShortenUrlAsync(OriginalUrl);
        await FollowAsync(created.ShortUrl);
        await DeleteAllShortUrlsAsync();

        await using var otherInstance = TestHost.CreateAnotherInstance();
        using var otherClient = CreateClient(otherInstance);

        // Act
        var redirect = await FollowAsync(created.ShortUrl, otherClient);

        // Assert
        var cachedKeys = TestHost.FindRedisKeysAsync($"*short-url:{created.Code}");
        Assert.Single(await cachedKeys.ToListAsync(TestCancellationToken));
        Assert.Equal(HttpStatusCode.Found, redirect.StatusCode);
        Assert.Equal(OriginalUrl, LocationOf(redirect));
    }

    [Fact]
    public async Task An_Unknown_Code_Is_Not_Cached_So_An_Alias_Created_Later_Works_At_Once()
    {
        // Arrange
        var notYetCreated = await FollowAsync($"{TestHost.ShortUrlsBaseUrl}/coming-soon");

        // Act
        var created = await ShortenUrlAsync(OriginalUrl, alias: "coming-soon");
        var redirect = await FollowAsync(created.ShortUrl);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, notYetCreated.StatusCode);
        Assert.Equal(HttpStatusCode.Found, redirect.StatusCode);
        Assert.Equal(OriginalUrl, LocationOf(redirect));
    }

    [Fact]
    public async Task Shortening_Does_Not_Cache_The_Short_Url()
    {
        // Arrange
        var created = await ShortenUrlAsync(OriginalUrl);
        await DeleteAllShortUrlsAsync();

        // Act
        var redirect = await FollowAsync(created.ShortUrl);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, redirect.StatusCode);
    }

    private async Task DeleteAllShortUrlsAsync()
    {
        var deleted = await TestHost.ExecuteSqlAsync("DELETE FROM short_urls", TestCancellationToken);

        Assert.Equal(1, deleted);
    }
}
