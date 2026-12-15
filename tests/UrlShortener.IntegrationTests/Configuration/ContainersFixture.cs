[assembly: Xunit.AssemblyFixture(typeof(UrlShortener.IntegrationTests.Configuration.ContainersFixture))]

namespace UrlShortener.IntegrationTests.Configuration;

using Npgsql;
using StackExchange.Redis;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;
using Xunit;

// One Postgres and one Redis for the whole run; every test host gets its own database in each.
public sealed class ContainersFixture : IAsyncLifetime
{
    private const int RedisDatabases = 16;

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18-alpine").Build();
    private readonly RedisContainer _redis = new RedisBuilder("redis:alpine").Build();

    private int _reservedStores;
    private ConnectionMultiplexer _redisAdmin;

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync());

        var redisConnectionString = _redis.GetConnectionString();

        _redisAdmin = await ConnectionMultiplexer.ConnectAsync($"{redisConnectionString},allowAdmin=true");
    }

    public TestStores ReserveStores(string hostName)
    {
        var index = Interlocked.Increment(ref _reservedStores) - 1;

        if (index >= RedisDatabases)
            throw new InvalidOperationException($"Redis has {RedisDatabases} databases, one per test host; start it with more to add test hosts.");

        var databaseName = $"url_shortener_{hostName}_{index}";

        // The API creates the database when it migrates on start-up.
        var postgresConnection = new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString())
        {
            Database = databaseName.ToLowerInvariant()
        };
        var postgresConnectionString = postgresConnection.ConnectionString;
        var redisConnectionString = _redis.GetConnectionString();

        var settings = new Dictionary<string, string>
        {
            ["ConnectionStrings:Postgres"] = postgresConnectionString,
            ["ConnectionStrings:Redis"] = $"{redisConnectionString},defaultDatabase={index}"
        };

        var redisServers = _redisAdmin.GetServers();

        return new TestStores(settings, postgresConnectionString, redisServers.Single(), index);
    }

    public async ValueTask DisposeAsync()
    {
        _redisAdmin?.Dispose();

        var postgresDisposal = _postgres.DisposeAsync();
        var redisDisposal = _redis.DisposeAsync();

        await postgresDisposal;
        await redisDisposal;
    }
}
