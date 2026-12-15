namespace UrlShortener.Infrastructure.HealthCheck;

using Microsoft.Extensions.Diagnostics.HealthChecks;

public sealed record HealthCheckResponse
{
    public string Status { get; init; }

    public IEnumerable<HealthCheck> Checks { get; init; } = [];

    public TimeSpan TotalDuration { get; init; }

    public static HealthCheckResponse From(HealthReport report)
    {
        var status = report.Status;
        var entries = report.Entries;

        return new HealthCheckResponse
        {
            Status = status.ToString(),
            Checks = entries.Select(entry => HealthCheck.From(entry.Key, entry.Value)).ToList(),
            TotalDuration = report.TotalDuration
        };
    }
}

public sealed record HealthCheck
{
    public string Status { get; init; }

    public string Component { get; init; }

    public string Description { get; init; }

    public TimeSpan Duration { get; init; }

    public string Error { get; init; }

    public static HealthCheck From(string component, HealthReportEntry entry)
    {
        var status = entry.Status;
        var exception = entry.Exception;

        return new HealthCheck
        {
            Component = component,
            Status = status.ToString(),
            Description = entry.Description,
            Duration = entry.Duration,
            Error = exception?.Message
        };
    }
}
