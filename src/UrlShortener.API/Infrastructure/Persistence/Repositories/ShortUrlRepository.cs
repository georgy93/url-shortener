namespace UrlShortener.Infrastructure.Persistence.Repositories;

using Domain.ShortUrls;
using Microsoft.EntityFrameworkCore;
using Npgsql;

internal sealed class ShortUrlRepository(AppDbContext dbContext) : IShortUrlRepository
{
    public async Task<bool> TryAddAsync(ShortUrl shortUrl, CancellationToken cancellationToken)
    {
        var entry = dbContext.Add(shortUrl);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);

            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Otherwise the next SaveChanges of this scope would try to insert it again.
            entry.State = EntityState.Detached;

            return false;
        }
    }
}