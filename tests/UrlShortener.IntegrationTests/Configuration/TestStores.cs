namespace UrlShortener.IntegrationTests.Configuration;

using Npgsql;
using Respawn;
using StackExchange.Redis;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

// One test host's share of the containers: its own Postgres database and Redis database.
public sealed class TestStores(
    IReadOnlyDictionary<string, string> settings,
    string postgresConnectionString,
    IServer redis,
    int redisDatabase)
{
    private Respawner _respawner;

    public IReadOnlyDictionary<string, string> Settings => settings;

    public async Task ResetAsync(CancellationToken cancellationToken)
    {
        await using (var connection = new NpgsqlConnection(postgresConnectionString))
        {
            await connection.OpenAsync(cancellationToken);

            // Created on first use, once the host has migrated the database.
            _respawner ??= await Respawner.CreateAsync(connection, new RespawnerOptions
            {
                DbAdapter = DbAdapter.Postgres,
                SchemasToInclude = ["public"],
                TablesToIgnore = ["__EFMigrationsHistory"]
            });

            await _respawner.ResetAsync(connection);
        }

        await redis.FlushDatabaseAsync(redisDatabase);
    }

    /// <summary>Changes the data behind the API's back, e.g. to tell a cached answer from a fresh one.</summary>
    public async Task<int> ExecuteSqlAsync(string sql, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(postgresConnectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new NpgsqlCommand(sql, connection);

        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public IAsyncEnumerable<RedisKey> FindRedisKeysAsync(string pattern) => redis.KeysAsync(redisDatabase, pattern);
}
