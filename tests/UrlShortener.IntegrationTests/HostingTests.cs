namespace UrlShortener.IntegrationTests;

using Configuration;
using Infrastructure.HealthCheck;
using System;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;

[Collection<HostingCollection>]
public class HostingTests(TestHost host) : IntegrationTest(host)
{
    [Fact]
    public async Task The_Health_Check_Reports_Postgres_And_Redis_Healthy()
    {
        // Act
        var response = await TestClient.GetAsync("/health", TestCancellationToken);
        var report = await ReadAsync<HealthCheckResponse>(response);

        // Assert
        var checks = report.Checks;
        var components = checks.Select(check => check.Component);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", report.Status);
        Assert.Equal(["Postgres", "Redis"], components.Order());
        Assert.All(checks, check => Assert.Equal("Healthy", check.Status));
    }

    [Fact]
    public async Task The_Swagger_Document_Describes_Every_Endpoint()
    {
        // Act
        var response = await TestClient.GetAsync("/swagger/v1/swagger.json", TestCancellationToken);
        var body = await ReadBodyAsync(response);

        // Assert
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        var paths = root.GetProperty("paths");
        var pathProperties = paths.EnumerateObject();
        var pathNames = pathProperties.Select(path => path.Name);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["/api/v1/short-urls", "/api/v1/short-urls/{code}", "/{code}"], pathNames.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task The_Swagger_Document_Has_Examples_To_Try_Shortening_With()
    {
        // Act
        var response = await TestClient.GetAsync("/swagger/v1/swagger.json", TestCancellationToken);
        var body = await ReadBodyAsync(response);

        // Assert
        using var document = JsonDocument.Parse(body);
        var shorten = At(document.RootElement, "paths", "/api/v1/short-urls", "post");
        var requestExamples = At(shorten, "requestBody", "content", "application/json", "examples");
        var requestExampleNames = requestExamples.EnumerateObject();
        var createdExample = At(shorten, "responses", "201", "content", "application/json", "example");
        var shortUrl = At(createdExample, "shortUrl");

        Assert.Equal(["Generated code", "Custom alias", "Expiring"], requestExampleNames.Select(example => example.Name));
        Assert.Equal($"{TestHost.ShortUrlsBaseUrl}/aB3xY9z", shortUrl.GetString());
    }

    private static JsonElement At(JsonElement element, params string[] path)
    {
        foreach (var name in path)
            element = element.GetProperty(name);

        return element;
    }
}
