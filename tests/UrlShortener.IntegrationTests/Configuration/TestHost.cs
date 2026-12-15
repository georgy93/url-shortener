namespace UrlShortener.IntegrationTests.Configuration;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using ZiggyCreatures.Caching.Fusion;

// The API on its own stores, shared by the tests of one collection. Collections run in parallel, the tests of a
// collection one at a time. Derive from it to change settings or replace services for a collection.
public class TestHost(ContainersFixture containers) : WebApplicationFactory<Program>, IAsyncLifetime
{
    /// <summary>The origin short URLs are served from in the tests; the test server answers on any host.</summary>
    public const string ShortUrlsBaseUrl = "https://sho.rt";

    private TestStores _stores;

    public async ValueTask InitializeAsync()
    {
        _stores = containers.ReserveStores(GetType().Name);

        // StartServer blocks while Program migrates the database; Task.Run keeps that off xUnit's limited test threads.
        await Task.Run(StartServer);
    }

    // Runs before every test, so each one starts from the migrated schema and empty caches.
    public async Task ResetAsync(CancellationToken cancellationToken)
    {
        await _stores.ResetAsync(cancellationToken);

        // The stores are empty now, so this instance's memory cache has to be too.
        var cache = Services.GetRequiredService<IFusionCache>();

        await cache.ClearAsync(allowFailSafe: false, token: cancellationToken);
    }

    public Task<int> ExecuteSqlAsync(string sql, CancellationToken cancellationToken) => _stores.ExecuteSqlAsync(sql, cancellationToken);

    public IAsyncEnumerable<RedisKey> FindRedisKeysAsync(string pattern) => _stores.FindRedisKeysAsync(pattern);

    /// <summary>One more instance of the API on the same Postgres and Redis, with a memory of its own: as behind a load balancer.</summary>
    public WebApplicationFactory<Program> CreateAnotherInstance() => WithWebHostBuilder(_ => { });

    protected virtual void ConfigureSettings(IDictionary<string, string> settings)
    {
    }

    protected virtual void ConfigureServices(IServiceCollection services)
    {
    }

    // UseSetting rather than ConfigureAppConfiguration: Program reads the connection strings while it builds the host,
    // before app configuration added here applies, whereas these settings reach it as command-line arguments.
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var settings = new Dictionary<string, string>(_stores.Settings)
        {
            ["ShortUrls:BaseUrl"] = ShortUrlsBaseUrl
        };
        ConfigureSettings(settings);

        foreach (var (key, value) in settings)
            builder.UseSetting(key, value);

        builder.ConfigureTestServices(ConfigureServices);
    }
}
