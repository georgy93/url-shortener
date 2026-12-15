namespace UrlShortener.Infrastructure.Persistence.Extensions;

using Logging;
using Microsoft.EntityFrameworkCore;

public static class MigrationsExtensions
{
    extension<TDbContext>(IHost host) where TDbContext : DbContext
    {
        // Safe with several instances starting at once: EF Core holds a database lock while it migrates.
        public async Task MigrateDatabaseAsync(CancellationToken cancellationToken = default)
        {
            var hostServices = host.Services;
            await using var serviceScope = hostServices.CreateAsyncScope();

            var services = serviceScope.ServiceProvider;
            var logger = services.GetRequiredService<ILogger<TDbContext>>();
            var dbContext = services.GetRequiredService<TDbContext>();
            var database = dbContext.Database;
            var dbContextName = typeof(TDbContext).Name;

            try
            {
                logger.LogMigratingDatabase(dbContextName);

                await database.MigrateAsync(cancellationToken);

                logger.LogMigratedDatabase(dbContextName);
            }
            catch (Exception ex)
            {
                logger.LogDatabaseMigrationFailed(ex, dbContextName);

                throw;
            }
        }
    }
}
