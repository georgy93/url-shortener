namespace UrlShortener.IntegrationTests;

using Application.Common.Dtos;
using Application.Features.ShortUrls.Shorten;
using Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using Web;
using Xunit;

public abstract class IntegrationTest(TestHost host) : IAsyncLifetime
{
    protected TestHost TestHost { get; } = host;

    protected HttpClient TestClient { get; } = CreateClient(host);

    protected CancellationToken TestCancellationToken { get; } = TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await TestHost.ResetAsync(TestCancellationToken);

    public ValueTask DisposeAsync()
    {
        TestClient.Dispose();

        return ValueTask.CompletedTask;
    }

    // The redirects are what is under test, so the client reports them rather than following them.
    protected static HttpClient CreateClient(WebApplicationFactory<Program> instance) =>
        instance.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    protected Task<HttpResponseMessage> ShortenAsync(ShortenUrlCommand command, HttpClient client = null)
    {
        var sender = client ?? TestClient;

        return sender.PostAsJsonAsync(ApiRoutes.ShortUrls.Shorten, command, TestCancellationToken);
    }

    protected async Task<ShortUrlDto> ShortenUrlAsync(string originalUrl, string alias = null, DateTimeOffset? expiresAt = null)
    {
        var command = new ShortenUrlCommand { OriginalUrl = originalUrl, Alias = alias, ExpiresAt = expiresAt };

        using var response = await ShortenAsync(command);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return await ReadAsync<ShortUrlDto>(response);
    }

    /// <summary>Opens a short URL as a browser would: the whole URL, host included.</summary>
    protected Task<HttpResponseMessage> FollowAsync(string shortUrl, HttpClient client = null)
    {
        var sender = client ?? TestClient;

        return sender.GetAsync(shortUrl, TestCancellationToken);
    }

    protected Task<HttpResponseMessage> GetDetailsAsync(string code)
    {
        var route = ApiRoutes.ShortUrls.GetFor(code);

        return TestClient.GetAsync(route, TestCancellationToken);
    }

    protected async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        var content = response.Content;

        return await content.ReadFromJsonAsync<T>(TestCancellationToken);
    }

    protected async Task<string> ReadBodyAsync(HttpResponseMessage response)
    {
        var content = response.Content;

        return await content.ReadAsStringAsync(TestCancellationToken);
    }

    /// <summary>The names of the fields a 400 response says are invalid.</summary>
    protected async Task<IEnumerable<string>> ReadInvalidFieldsAsync(HttpResponseMessage response)
    {
        var problem = await ReadAsync<HttpValidationProblemDetails>(response);
        var errors = problem.Errors;

        return errors.Keys;
    }

    // OriginalString: the header exactly as sent; Uri.ToString() would unescape it.
    protected static string LocationOf(HttpResponseMessage response)
    {
        var headers = response.Headers;
        var location = headers.Location;

        return location?.OriginalString;
    }

    protected static string MediaTypeOf(HttpResponseMessage response)
    {
        var content = response.Content;
        var headers = content.Headers;
        var contentType = headers.ContentType;

        return contentType?.MediaType;
    }
}
