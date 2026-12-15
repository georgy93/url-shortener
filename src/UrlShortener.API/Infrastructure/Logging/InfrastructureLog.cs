namespace UrlShortener.Infrastructure.Logging;

internal static partial class InfrastructureLog
{
    [LoggerMessage(LogLevel.Information, "Migrating database associated with context {DbContextName}.")]
    public static partial void LogMigratingDatabase(this ILogger logger, string dbContextName);

    [LoggerMessage(LogLevel.Information, "Migrated database associated with context {DbContextName}.")]
    public static partial void LogMigratedDatabase(this ILogger logger, string dbContextName);

    [LoggerMessage(LogLevel.Error, "An error occurred while migrating the database used on context {DbContextName}.")]
    public static partial void LogDatabaseMigrationFailed(this ILogger logger, Exception exception, string dbContextName);

    [LoggerMessage(LogLevel.Warning, "The rate limiting store is unavailable; requests are let through until it is back.")]
    public static partial void LogRateLimitStoreUnavailable(this ILogger logger, Exception exception);
}
