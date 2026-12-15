namespace UrlShortener.Web;

using Endpoints;
using Infrastructure.HealthCheck;
using Infrastructure.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Net.Http.Headers;
using Middlewares;
using Routing;
using Swagger;
using System.Text.Json;

public static class DependencyInjection
{
    private static readonly JsonSerializerOptions HealthReportJsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    extension(IServiceCollection services)
    {
        public IServiceCollection AddPresentation(IConfiguration configuration) => services
            .AddCustomWebApi()
            .AddSwagger(configuration);

        private IServiceCollection AddCustomWebApi()
        {
            services.Configure<RouteOptions>(options => options.SetParameterPolicy<ShortCodeRouteConstraint>(ShortCodeRouteConstraint.Name));

            services.AddProblemDetails(options => options.CustomizeProblemDetails = AddExceptionInDevelopment);

            services.AddExceptionHandler<GlobalExceptionHandler>();

            return services.AddCors(options =>
            {
                options.AddPolicy("AllowAll", builder => builder
                    .AllowAnyOrigin()
                    .AllowAnyMethod()
                    .AllowAnyHeader()
                    .WithExposedHeaders(RateLimitHeaders.Policy, RateLimitHeaders.RateLimit, HeaderNames.RetryAfter, HeaderNames.Location));
            });
        }
    }

    extension(WebApplication app)
    {
        public WebApplication UsePresentation(IConfiguration configuration)
        {
            var environment = app.Environment;

            // First, so that it catches exceptions from every middleware after it.
            app.UseExceptionHandler();
            app.UseStatusCodePages();

            if (!environment.IsDevelopment())
                app.UseHsts();

            // The order of the middleware matters: Swagger answers its own paths before routing sees them,
            // and the rate limiter needs routing first to know an endpoint's policy.
            app.UseSwagger(configuration)
               .UseHttpsRedirection()
               .UseRouting()
               .UseCors("AllowAll")
               .UseRateLimiter();

            // Probes come often and from one address; they must not use up, or be refused by, the rate limit.
            app.MapHealthChecks("/health", new HealthCheckOptions { ResponseWriter = WriteHealthReportAsync })
               .DisableRateLimiting();

            app.MapShortUrlEndpoints();

            return app;
        }
    }

    // Only for real server errors: for 4xx the title/detail/errors already say what is wrong.
    private static void AddExceptionInDevelopment(ProblemDetailsContext context)
    {
        var httpContext = context.HttpContext;
        var services = httpContext.RequestServices;
        var environment = services.GetRequiredService<IHostEnvironment>();
        var problemDetails = context.ProblemDetails;
        var exception = context.Exception;

        if (environment.IsDevelopment() && exception is not null && problemDetails.Status >= StatusCodes.Status500InternalServerError)
        {
            var extensions = problemDetails.Extensions;

            extensions["exception"] = exception.ToString();
        }
    }

    private static Task WriteHealthReportAsync(HttpContext context, HealthReport report)
    {
        var response = context.Response;
        var body = HealthCheckResponse.From(report);

        return response.WriteAsJsonAsync(body, HealthReportJsonOptions, context.RequestAborted);
    }
}
