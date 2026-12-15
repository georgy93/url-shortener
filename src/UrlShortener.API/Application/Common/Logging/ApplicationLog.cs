namespace UrlShortener.Application.Common.Logging;

internal static partial class ApplicationLog
{
    // Not the original URL: it may carry tokens or personal data in its query.
    [LoggerMessage(LogLevel.Information, "Created short URL {Code}.")]
    public static partial void LogShortUrlCreated(this ILogger logger, string code);

    [LoggerMessage(LogLevel.Warning, "Generated code {Code} was already taken (attempt {Attempt} of {MaxAttempts}); generating another.")]
    public static partial void LogGeneratedCodeTaken(this ILogger logger, string code, int attempt, int maxAttempts);
}