namespace UrlShortener.Infrastructure.RateLimiting;

using Microsoft.AspNetCore.RateLimiting;
using System.Globalization;
using System.Threading.RateLimiting;

internal static class RateLimitingSetup
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddCustomRateLimiting(IConfiguration configuration)
        {
            var section = configuration.GetSection(RateLimitingSettings.SectionName);
            var configuredSettings = section.Get<RateLimitingSettings>();
            var store = configuredSettings?.Store ?? RateLimitStore.Redis;

            services
                .AddOptions<RateLimitingSettings>()
                .Bind(section)
                .Validate(settings => settings.IsValid,
                          $"{RateLimitingSettings.SectionName}:{nameof(RateLimitingSettings.GlobalPerIp)} and :{nameof(RateLimitingSettings.Shortening)} need a positive PermitLimit and Window.")
                .ValidateOnStart();

            services.AddHttpContextAccessor();

            _ = store switch
            {
                RateLimitStore.Redis => services.AddSingleton<IFixedWindowCounter, RedisFixedWindowCounter>(),
                RateLimitStore.InMemory => services.AddSingleton<IFixedWindowCounter, InMemoryFixedWindowCounter>(),
                _ => throw new InvalidOperationException($"Unknown rate limiting store '{store}'.")
            };

            return services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.OnRejected = WriteRejectionAsync;

                // Checked before the endpoint's own policy, on every endpoint that doesn't opt out with DisableRateLimiting.
                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                    GetFixedWindowPartition(httpContext, RateLimitPolicies.Global, settings => settings.GlobalPerIp));

                options.AddPolicy(RateLimitPolicies.Shortening, httpContext =>
                    GetFixedWindowPartition(httpContext, RateLimitPolicies.Shortening, settings => settings.Shortening));
            });
        }
    }

    private static RateLimitPartition<string> GetFixedWindowPartition(
        HttpContext httpContext, string policyName, Func<RateLimitingSettings, FixedWindowSettings> selectWindow)
    {
        var services = httpContext.RequestServices;
        var options = services.GetRequiredService<IOptions<RateLimitingSettings>>();
        var settings = options.Value;
        var window = selectWindow(settings);
        var clientAddress = GetClientAddress(httpContext);

        return RateLimitPartition.Get($"ip:{clientAddress}", key => new FixedWindowCounterRateLimiter(
            services.GetRequiredService<IFixedWindowCounter>(),
            new FixedWindowRule(policyName, $"{settings.KeyPrefix}:ratelimit:{policyName}:{key}", window.PermitLimit, window.Window),
            services.GetRequiredService<IHttpContextAccessor>(),
            services.GetRequiredService<ILogger<FixedWindowCounterRateLimiter>>()));
    }

    // Behind a reverse proxy this is the proxy's address, shared by every client, unless forwarded headers are set up.
    private static string GetClientAddress(HttpContext httpContext)
    {
        var connection = httpContext.Connection;
        var address = connection.RemoteIpAddress;

        return address?.ToString() ?? "unknown";
    }

    private static async ValueTask WriteRejectionAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        var httpContext = context.HttpContext;
        var lease = context.Lease;
        var response = httpContext.Response;

        if (lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            var headers = response.Headers;
            var retryAfterSeconds = RateLimitHeaders.ToSeconds(retryAfter);

            headers.RetryAfter = retryAfterSeconds.ToString(CultureInfo.InvariantCulture);
        }

        var services = httpContext.RequestServices;
        var problemDetailsService = services.GetRequiredService<IProblemDetailsService>();

        await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails =
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Too many requests.",
                Detail = "The rate limit for this endpoint was exceeded. Retry after the number of seconds in the Retry-After header."
            }
        });
    }
}
