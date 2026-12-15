namespace UrlShortener.Application;

using Common;
using Common.Settings;
using Domain.ShortUrls;
using Features.ShortUrls;
using FluentValidation;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddApplication(IConfiguration configuration)
        {
            services
                .AddOptions<ShortUrlSettings>()
                .Bind(configuration.GetSection(ShortUrlSettings.SectionName))
                .Validate(settings => settings.IsValid,
                          $"{ShortUrlSettings.SectionName}:{nameof(ShortUrlSettings.BaseUrl)} must be an http(s) origin without a path, " +
                          $"and {nameof(ShortUrlSettings.CodeLength)} between {ShortCode.MinLength} and {ShortCode.MaxLength}.")
                .ValidateOnStart();

            services.AddValidatorsFromAssemblyContaining(typeof(BaseValidator<>));

            // One error per property, but every property is validated.
            ValidatorOptions.Global.DefaultRuleLevelCascadeMode = CascadeMode.Stop;

            return services
                .AddSingleton<ShortUrlReader>()
                .AddMediatR(cfg =>
                {
                    cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly);
                    cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
                });
        }
    }
}
