namespace UrlShortener.Web.Swagger;

using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.Filters;
using System.IO;
using System.Reflection;

internal static class SwaggerSetup
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddSwagger(IConfiguration configuration) => services
            .AddEndpointsApiExplorer()
            .AddSwaggerGen(options =>
            {
                var settings = GetSettings(configuration);

                options.SwaggerDoc(settings.Version, new OpenApiInfo
                {
                    Title = settings.Title,
                    Description = settings.Description,
                    Version = settings.Version
                });

                options.IncludeXmlComments(GetXmlCommentsPath());
                options.ExampleFilters();
            })
            .AddSwaggerExamplesFromAssemblyOf<Program>();
    }

    extension(IApplicationBuilder app)
    {
        public IApplicationBuilder UseSwagger(IConfiguration configuration)
        {
            var settings = GetSettings(configuration);

            return app
                .UseSwagger(options => options.RouteTemplate = settings.JsonRoute)
                .UseSwaggerUI(options => options.SwaggerEndpoint(settings.UIEndpoint, settings.Description));
        }
    }

    private static SwaggerSettings GetSettings(IConfiguration configuration)
    {
        var section = configuration.GetSection(nameof(SwaggerSettings));

        return section.Get<SwaggerSettings>();
    }

    private static string GetXmlCommentsPath()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var assemblyName = assembly.GetName();

        return Path.Combine(AppContext.BaseDirectory, $"{assemblyName.Name}.xml");
    }
}