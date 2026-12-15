namespace UrlShortener.IntegrationTests;

using Application.Common.Dtos;
using Application.Features.ShortUrls.Shorten;
using Configuration;
using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Web;
using Xunit;

[Collection<ShortUrlsCollection>]
public class ShortUrlsTests(TestHost host) : IntegrationTest(host)
{
    private const string OriginalUrl = "https://example.com/some/very/long/path?with=query&and=more#section";

    [Fact]
    public async Task Shortening_A_Url_Returns_A_Short_Url_That_Redirects_To_It()
    {
        // Arrange
        var startedAt = DateTimeOffset.UtcNow;

        // Act
        var response = await ShortenAsync(new ShortenUrlCommand { OriginalUrl = OriginalUrl });
        var created = await ReadAsync<ShortUrlDto>(response);
        var redirect = await FollowAsync(created.ShortUrl);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Matches("^[0-9A-Za-z]{7}$", created.Code);
        Assert.Equal($"{TestHost.ShortUrlsBaseUrl}/{created.Code}", created.ShortUrl);
        Assert.Equal(OriginalUrl, created.OriginalUrl);
        Assert.InRange(created.CreatedAt, startedAt, DateTimeOffset.UtcNow);
        Assert.Null(created.ExpiresAt);
        Assert.Equal($"/{ApiRoutes.ShortUrls.GetFor(created.Code)}", LocationOf(response));
        Assert.Equal(HttpStatusCode.Found, redirect.StatusCode);
        Assert.Equal(OriginalUrl, LocationOf(redirect));
    }

    [Fact]
    public async Task Getting_A_Short_Url_Returns_What_Shortening_Returned()
    {
        // Arrange
        var now = DateTimeOffset.UtcNow;
        var created = await ShortenUrlAsync(OriginalUrl, expiresAt: now.AddDays(7));

        // Act
        var response = await GetDetailsAsync(created.Code);
        var details = await ReadAsync<ShortUrlDto>(response);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(created, details);
    }

    [Fact]
    public async Task Shortening_The_Same_Url_Twice_Gives_Two_Short_Urls()
    {
        // Act
        var first = await ShortenUrlAsync(OriginalUrl);
        var second = await ShortenUrlAsync(OriginalUrl);
        var firstRedirect = await FollowAsync(first.ShortUrl);
        var secondRedirect = await FollowAsync(second.ShortUrl);

        // Assert
        Assert.NotEqual(first.Code, second.Code);
        Assert.Equal(OriginalUrl, LocationOf(firstRedirect));
        Assert.Equal(OriginalUrl, LocationOf(secondRedirect));
    }

    [Fact]
    public async Task Shortening_With_An_Alias_Uses_It_As_The_Code()
    {
        // Act
        var created = await ShortenUrlAsync(OriginalUrl, alias: "Spring-Sale_2026");
        var redirect = await FollowAsync($"{TestHost.ShortUrlsBaseUrl}/Spring-Sale_2026");

        // Assert
        Assert.Equal("Spring-Sale_2026", created.Code);
        Assert.Equal($"{TestHost.ShortUrlsBaseUrl}/Spring-Sale_2026", created.ShortUrl);
        Assert.Equal(HttpStatusCode.Found, redirect.StatusCode);
        Assert.Equal(OriginalUrl, LocationOf(redirect));
    }

    [Fact]
    public async Task Shortening_With_An_Alias_That_Is_Taken_Returns_Conflict_And_Keeps_The_First()
    {
        // Arrange
        var first = await ShortenUrlAsync("https://example.com/first", alias: "taken");

        // Act
        var response = await ShortenAsync(new ShortenUrlCommand { OriginalUrl = "https://example.com/second", Alias = "taken" });
        var redirect = await FollowAsync(first.ShortUrl);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("https://example.com/first", LocationOf(redirect));
    }

    [Fact]
    public async Task Aliases_Are_Case_Sensitive()
    {
        // Act
        var lower = await ShortenUrlAsync("https://example.com/lower", alias: "promo");
        var upper = await ShortenUrlAsync("https://example.com/upper", alias: "PROMO");
        var lowerRedirect = await FollowAsync(lower.ShortUrl);
        var upperRedirect = await FollowAsync(upper.ShortUrl);

        // Assert
        Assert.Equal("https://example.com/lower", LocationOf(lowerRedirect));
        Assert.Equal("https://example.com/upper", LocationOf(upperRedirect));
    }

    [Fact]
    public async Task An_International_Url_Redirects_To_Its_Ascii_Form()
    {
        // Act
        var created = await ShortenUrlAsync("https://bücher.de/straße?q=ä");
        var redirect = await FollowAsync(created.ShortUrl);

        // Assert
        Assert.Equal(HttpStatusCode.Found, redirect.StatusCode);
        Assert.Equal("https://xn--bcher-kva.de/stra%C3%9Fe?q=%C3%A4", LocationOf(redirect));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a url")]
    [InlineData("/relative/path")]
    [InlineData("example.com/no-scheme")]
    [InlineData("ftp://example.com/file")]
    [InlineData("javascript:alert(1)")]
    [InlineData("mailto:someone@example.com")]
    [InlineData("https://bank.example@evil.example/login")]
    [InlineData(TestHost.ShortUrlsBaseUrl + "/abc1234")]
    [InlineData("http://SHO.RT:8080/loop")]
    public async Task Shortening_An_Invalid_Url_Returns_BadRequest(string originalUrl)
    {
        // Act
        var response = await ShortenAsync(new ShortenUrlCommand { OriginalUrl = originalUrl });
        var invalidFields = await ReadInvalidFieldsAsync(response);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("originalUrl", invalidFields);
    }

    [Fact]
    public async Task Shortening_A_Too_Long_Url_Returns_BadRequest()
    {
        // Arrange
        var tooLongUrl = "https://example.com/" + new string('a', 2029);

        // Act
        var response = await ShortenAsync(new ShortenUrlCommand { OriginalUrl = tooLongUrl });
        var invalidFields = await ReadInvalidFieldsAsync(response);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("originalUrl", invalidFields);
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("0123456789ABCDEFGHIJKLMNOPQRSTUVW")]
    [InlineData("has space")]
    [InlineData("dot.ted")]
    [InlineData("sla/sh")]
    [InlineData("ünïcode")]
    [InlineData("api")]
    [InlineData("Health")]
    [InlineData("swagger")]
    public async Task Shortening_With_An_Invalid_Alias_Returns_BadRequest(string alias)
    {
        // Act
        var response = await ShortenAsync(new ShortenUrlCommand { OriginalUrl = OriginalUrl, Alias = alias });
        var invalidFields = await ReadInvalidFieldsAsync(response);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("alias", invalidFields);
    }

    [Fact]
    public async Task Shortening_With_An_Expiry_In_The_Past_Returns_BadRequest()
    {
        // Arrange
        var now = DateTimeOffset.UtcNow;

        // Act
        var response = await ShortenAsync(new ShortenUrlCommand { OriginalUrl = OriginalUrl, ExpiresAt = now.AddMinutes(-1) });
        var invalidFields = await ReadInvalidFieldsAsync(response);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("expiresAt", invalidFields);
    }

    [Fact]
    public async Task Every_Invalid_Field_Is_Reported_At_Once()
    {
        // Arrange
        var now = DateTimeOffset.UtcNow;

        // Act
        var response = await ShortenAsync(new ShortenUrlCommand { OriginalUrl = "nope", Alias = "x", ExpiresAt = now.AddDays(-1) });
        var invalidFields = await ReadInvalidFieldsAsync(response);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["alias", "expiresAt", "originalUrl"], invalidFields.Order());
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("""{ "originalUrl": 42 }""")]
    [InlineData("")]
    public async Task Shortening_With_A_Malformed_Body_Returns_BadRequest(string body)
    {
        // Arrange
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        // Act
        var response = await TestClient.PostAsync(ApiRoutes.ShortUrls.Shorten, content, TestCancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("abc1234")]
    [InlineData("favicon.ico")]
    [InlineData("api")]
    [InlineData("a")]
    public async Task Following_An_Unknown_Short_Url_Returns_NotFound(string code)
    {
        // Act
        var redirect = await FollowAsync($"{TestHost.ShortUrlsBaseUrl}/{code}");
        var details = await GetDetailsAsync(code);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, redirect.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, details.StatusCode);
    }

    [Fact]
    public async Task An_Unknown_Short_Url_Is_Answered_With_Problem_Details()
    {
        // Act
        var response = await FollowAsync($"{TestHost.ShortUrlsBaseUrl}/abc1234");
        var body = await ReadBodyAsync(response);

        // Assert
        Assert.Equal("application/problem+json", MediaTypeOf(response));
        Assert.Contains("Short URL 'abc1234' was not found.", body);
    }

    [Fact]
    public async Task Following_A_Short_Url_Over_Plain_Http_Works_Too()
    {
        // Arrange
        var created = await ShortenUrlAsync(OriginalUrl);

        // Act
        var redirect = await TestClient.GetAsync($"/{created.Code}", TestCancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Found, redirect.StatusCode);
        Assert.Equal(OriginalUrl, LocationOf(redirect));
    }
}
