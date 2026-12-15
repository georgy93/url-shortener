namespace UrlShortener.IntegrationTests;

using Application.Features.ShortUrls.Shorten;
using Configuration;
using Infrastructure.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Xunit;

[Collection<RateLimitingCollection>]
public class RateLimitingTests(RateLimitingTestHost host) : IntegrationTest(host)
{
    private const int GlobalLimit = RateLimitingTestHost.GlobalPermitLimit;
    private const int ShorteningLimit = RateLimitingTestHost.ShorteningPermitLimit;
    private const int Window = RateLimitingTestHost.WindowSeconds;

    [Fact]
    public async Task Responses_Report_Every_Limit_That_Applies()
    {
        // Act
        var shortened = await ShortenAsync(NewCommand());
        var followed = await FollowAsync($"{TestHost.ShortUrlsBaseUrl}/abc1234");

        // Assert
        Assert.Equal(HttpStatusCode.Created, shortened.StatusCode);
        Assert.Equal([$"\"global\";q={GlobalLimit};w={Window}", $"\"shortening\";q={ShorteningLimit};w={Window}"], HeaderValues(shortened, RateLimitHeaders.Policy));
        Assert.Collection(HeaderValues(shortened, RateLimitHeaders.RateLimit),
            value => Assert.StartsWith($"\"global\";a={GlobalLimit - 1};w=", value),
            value => Assert.StartsWith($"\"shortening\";a={ShorteningLimit - 1};w=", value));
        Assert.Equal([$"\"global\";q={GlobalLimit};w={Window}"], HeaderValues(followed, RateLimitHeaders.Policy));
        Assert.Collection(HeaderValues(followed, RateLimitHeaders.RateLimit),
            value => Assert.StartsWith($"\"global\";a={GlobalLimit - 2};w=", value));
    }

    [Fact]
    public async Task Shortening_Too_Often_Returns_TooManyRequests_While_Short_Urls_Keep_Redirecting()
    {
        // Arrange
        var created = await ShortenUrlAsync("https://example.com/allowed");

        for (var i = 1; i < ShorteningLimit; i++)
            await ShortenUrlAsync("https://example.com/allowed");

        // Act
        var rejected = await ShortenAsync(NewCommand());
        var body = await ReadBodyAsync(rejected);
        var redirect = await FollowAsync(created.ShortUrl);

        // Assert
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Equal("application/problem+json", MediaTypeOf(rejected));
        Assert.Contains("Retry-After", body);
        Assert.InRange(RetryAfterSecondsOf(rejected), 1, Window);
        Assert.Contains(HeaderValues(rejected, RateLimitHeaders.RateLimit), value => value.StartsWith("\"shortening\";a=0;"));
        Assert.Equal(HttpStatusCode.Found, redirect.StatusCode);
    }

    [Fact]
    public async Task The_Global_Limit_Applies_Per_Client_Address()
    {
        // Arrange
        using var otherClient = CreateClientFrom(IPAddress.Parse("203.0.113.7"));

        for (var i = 0; i < GlobalLimit; i++)
            await FollowAsync($"{TestHost.ShortUrlsBaseUrl}/abc1234");

        // Act
        var rejected = await FollowAsync($"{TestHost.ShortUrlsBaseUrl}/abc1234");
        var fromAnotherAddress = await FollowAsync($"{TestHost.ShortUrlsBaseUrl}/abc1234", otherClient);

        // Assert
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, fromAnotherAddress.StatusCode);
    }

    [Fact]
    public async Task Every_Instance_Counts_Against_The_Same_Limit()
    {
        // Arrange
        await using var otherInstance = TestHost.CreateAnotherInstance();
        using var otherClient = CreateClient(otherInstance);

        for (var i = 0; i < ShorteningLimit; i++)
            await ShortenUrlAsync($"https://example.com/{i}");

        // Act
        var rejected = await ShortenAsync(NewCommand(), otherClient);

        // Assert
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
    }

    [Fact]
    public async Task Health_Checks_Are_Not_Rate_Limited()
    {
        // Act
        var responses = new List<HttpResponseMessage>();

        for (var i = 0; i < GlobalLimit * 2; i++)
            responses.Add(await TestClient.GetAsync("/health", TestCancellationToken));

        // Assert
        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.All(responses, response => Assert.Empty(HeaderValues(response, RateLimitHeaders.Policy)));
    }

    private static ShortenUrlCommand NewCommand() => new() { OriginalUrl = "https://example.com/" };

    // In policy name order: the server writes them in whatever order its response-start callbacks run.
    private static string[] HeaderValues(HttpResponseMessage response, string name)
    {
        var headers = response.Headers;

        return headers.TryGetValues(name, out var values) ? [.. values.Order()] : [];
    }

    private static int RetryAfterSecondsOf(HttpResponseMessage response)
    {
        var values = HeaderValues(response, HeaderNames.RetryAfter);

        return int.Parse(Assert.Single(values));
    }

    // The test server has no client address unless one is set; every other request comes from "unknown".
    private HttpClient CreateClientFrom(IPAddress address)
    {
        var server = TestHost.Server;
        var handler = server.CreateHandler(context => SetClientAddress(context, address));

        return new HttpClient(handler) { BaseAddress = server.BaseAddress };
    }

    private static void SetClientAddress(HttpContext context, IPAddress address)
    {
        var connection = context.Connection;

        connection.RemoteIpAddress = address;
    }
}
