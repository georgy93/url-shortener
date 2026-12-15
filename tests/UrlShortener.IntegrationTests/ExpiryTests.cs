namespace UrlShortener.IntegrationTests;

using Application.Common.Dtos;
using Application.Features.ShortUrls.Shorten;
using Configuration;
using System;
using System.Net;
using System.Threading.Tasks;
using Xunit;

[Collection<ExpiryCollection>]
public class ExpiryTests(ExpiryTestHost host) : IntegrationTest(host)
{
    private const string OriginalUrl = "https://example.com/limited-offer";

    private readonly ExpiryTestHost _host = host;

    [Fact]
    public async Task A_Short_Url_Redirects_Until_It_Expires_And_Is_Gone_From_Then_On()
    {
        // Arrange
        var time = _host.Time;
        var now = time.GetUtcNow();
        var created = await ShortenUrlAsync(OriginalUrl, expiresAt: now.AddHours(1));

        // Act
        var beforeExpiry = await FollowAsync(created.ShortUrl);
        time.Advance(TimeSpan.FromMinutes(59));
        var aMinuteBeforeExpiry = await FollowAsync(created.ShortUrl);
        time.Advance(TimeSpan.FromMinutes(1));
        var atExpiry = await FollowAsync(created.ShortUrl);
        time.Advance(TimeSpan.FromDays(30));
        var longAfterExpiry = await FollowAsync(created.ShortUrl);

        // Assert
        Assert.Equal(HttpStatusCode.Found, beforeExpiry.StatusCode);
        Assert.Equal(HttpStatusCode.Found, aMinuteBeforeExpiry.StatusCode);
        Assert.Equal(HttpStatusCode.Gone, atExpiry.StatusCode);
        Assert.Null(LocationOf(atExpiry));
        Assert.Equal(HttpStatusCode.Gone, longAfterExpiry.StatusCode);
    }

    [Fact]
    public async Task An_Expired_Short_Url_Is_Answered_With_Problem_Details()
    {
        // Arrange
        var time = _host.Time;
        var now = time.GetUtcNow();
        var created = await ShortenUrlAsync(OriginalUrl, expiresAt: now.AddMinutes(5));
        time.Advance(TimeSpan.FromMinutes(5));

        // Act
        var response = await FollowAsync(created.ShortUrl);
        var body = await ReadBodyAsync(response);

        // Assert
        Assert.Equal("application/problem+json", MediaTypeOf(response));
        Assert.Contains($"Short URL '{created.Code}' has expired.", body);
    }

    [Fact]
    public async Task The_Details_Of_An_Expired_Short_Url_Can_Still_Be_Read()
    {
        // Arrange
        var time = _host.Time;
        var now = time.GetUtcNow();
        var expiresAt = now.AddMinutes(5);
        var created = await ShortenUrlAsync(OriginalUrl, expiresAt: expiresAt);
        time.Advance(TimeSpan.FromHours(1));

        // Act
        var response = await GetDetailsAsync(created.Code);
        var details = await ReadAsync<ShortUrlDto>(response);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(expiresAt, details.ExpiresAt);
        Assert.Equal(created, details);
    }

    [Fact]
    public async Task A_Short_Url_Without_An_Expiry_Keeps_Redirecting()
    {
        // Arrange
        var time = _host.Time;
        var created = await ShortenUrlAsync(OriginalUrl);
        time.Advance(TimeSpan.FromDays(3650));

        // Act
        var redirect = await FollowAsync(created.ShortUrl);

        // Assert
        Assert.Equal(HttpStatusCode.Found, redirect.StatusCode);
        Assert.Equal(OriginalUrl, LocationOf(redirect));
    }

    [Fact]
    public async Task An_Expiry_In_Another_Offset_Is_Kept_As_The_Same_Moment_In_Utc()
    {
        // Arrange
        var time = _host.Time;
        var now = time.GetUtcNow();
        var tomorrow = now.AddDays(1);
        var tomorrowInSofia = tomorrow.ToOffset(TimeSpan.FromHours(2));

        // Act
        var created = await ShortenUrlAsync(OriginalUrl, expiresAt: tomorrowInSofia);

        // Assert
        var expiresAt = Assert.NotNull(created.ExpiresAt);
        Assert.Equal(TimeSpan.Zero, expiresAt.Offset);
        Assert.Equal(tomorrowInSofia, expiresAt);
    }

    [Fact]
    public async Task Shortening_With_An_Expiry_Of_Right_Now_Returns_BadRequest()
    {
        // Arrange
        var time = _host.Time;
        var now = time.GetUtcNow();

        // Act
        var response = await ShortenAsync(new ShortenUrlCommand { OriginalUrl = OriginalUrl, ExpiresAt = now });
        var invalidFields = await ReadInvalidFieldsAsync(response);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("expiresAt", invalidFields);
    }
}
