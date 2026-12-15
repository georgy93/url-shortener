namespace UrlShortener.Infrastructure;

using Application.Interfaces;
using Domain.ShortUrls;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Npgsql;
using Persistence;
using Persistence.Repositories;
using RateLimiting;
using ShortCodes;
using StackExchange.Redis;
using System.Data.Common;
using System.Text.Json;
using ZiggyCreatures.Caching.Fusion;
using ZiggyCreatures.Caching.Fusion.Serialization.SystemTextJson;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddInfrastructure(IConfiguration configuration) => services
            .AddPersistence(configuration)
            .AddCaching(configuration)
            .AddCustomRateLimiting(configuration)
            .AddServices();

        private IServiceCollection AddPersistence(IConfiguration configuration)
        {
            var connectionString = configuration.GetConnectionString("Postgres")
                ?? throw new InvalidOperationException("Postgres connection string is missing.");

            // One connection pool, shared by EF Core and Dapper.
            services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
            services.AddSingleton<DbDataSource>(sp => sp.GetRequiredService<NpgsqlDataSource>());

            services.AddDbContext<AppDbContext>((sp, options) => options
                .UseNpgsql(sp.GetRequiredService<NpgsqlDataSource>())
                // A taken code is expected, as the insert is the uniqueness check; any other failure reaches the exception handler, which logs it.
                .ConfigureWarnings(warnings => warnings.Log(
                    (CoreEventId.SaveChangesFailed, LogLevel.Debug),
                    (RelationalEventId.CommandError, LogLevel.Debug))));

            services
                .AddHealthChecks()
                .AddDbContextCheck<AppDbContext>(name: "Postgres");

            return services.AddScoped<IShortUrlRepository, ShortUrlRepository>();
        }

        private IServiceCollection AddCaching(IConfiguration configuration)
        {
            var redisConnectionString = configuration.GetConnectionString("Redis")
                ?? throw new InvalidOperationException("Redis connection string is missing.");

            services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisConnectionString));

            services
                .AddHealthChecks()
                .AddRedis(sp => sp.GetRequiredService<IConnectionMultiplexer>(), name: "Redis", timeout: TimeSpan.FromSeconds(3));

            static Task<IConnectionMultiplexer> GetMultiplexer(IServiceProvider sp) => Task.FromResult(sp.GetRequiredService<IConnectionMultiplexer>());

            // Exposed as HybridCache so the Application layer doesn't depend on FusionCache.
            // No backplane: short URLs never change once created, so no instance ever holds an entry that needs invalidating.
            // Add one with the first feature that edits or deletes them.
            services
                .AddFusionCache()
                .WithOptions(options =>
                {
                    options.CacheKeyPrefix = "url-shortener:";
                    options.DistributedCacheCircuitBreakerDuration = TimeSpan.FromSeconds(10);
                    // Factory errors are mostly unknown codes (404s), and any other one reaches the exception handler, which logs it.
                    options.FactoryErrorsLogLevel = LogLevel.Debug;
                })
                .WithDefaultEntryOptions(options =>
                {
                    options.Duration = TimeSpan.FromMinutes(10);
                    // Postgres down: keep redirecting with what is cached, for up to a day, retrying Postgres every 30 s.
                    options.IsFailSafeEnabled = true;
                    options.FailSafeMaxDuration = TimeSpan.FromDays(1);
                    options.FailSafeThrottleDuration = TimeSpan.FromSeconds(30);
                })
                // IncludeFields: FusionCache stores some of its own data in value tuples, whose items are fields.
                .WithSerializer(new FusionCacheSystemTextJsonSerializer(new JsonSerializerOptions { IncludeFields = true }))
                .WithDistributedCache(sp => new RedisCache(new RedisCacheOptions { ConnectionMultiplexerFactory = () => GetMultiplexer(sp) }))
                .AsHybridCache();

            return services;
        }

        private IServiceCollection AddServices() => services
            .AddSingleton(TimeProvider.System)
            .AddSingleton<IShortCodeGenerator, RandomShortCodeGenerator>();
    }
}
