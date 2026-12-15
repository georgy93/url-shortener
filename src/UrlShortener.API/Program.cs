namespace UrlShortener;

using Application;
using Infrastructure;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Extensions;
using Serilog;
using Web;

public sealed class Program
{
    private Program() { }

    public static async Task Main(string[] args)
    {
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        // Until the host's configured logger takes over; also logs a start-up failure.
        Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateLogger();

        try
        {
            var builder = WebApplication.CreateBuilder(args);
            var services = builder.Services;
            var configuration = builder.Configuration;
            var environment = builder.Environment;

            services.AddSerilog(
                (serviceProvider, logger) => logger
                    .ReadFrom.Configuration(configuration)
                    .ReadFrom.Services(serviceProvider)
                    .Enrich.FromLogContext()
                    .Enrich.WithProperty("Environment", environment.EnvironmentName),
                preserveStaticLogger: true);

            services
                .AddApplication(configuration)
                .AddInfrastructure(configuration)
                .AddPresentation(configuration);

            var app = builder.Build();

            await app.MigrateDatabaseAsync<AppDbContext>();

            app.UsePresentation(configuration);

            await app.RunAsync();
        }
        // HostAbortedException: the EF Core tools stop the host on purpose once it is built.
        catch (Exception ex) when (ex is not HostAbortedException)
        {
            Log.Fatal(ex, "Application start-up failed");

            throw;
        }
        finally
        {
            await Log.CloseAndFlushAsync();
        }
    }

    private static readonly EventHandler<UnobservedTaskExceptionEventArgs> OnUnobservedTaskException = (_, eventArgs) =>
        Log.Error(eventArgs.Exception, "UnobservedTaskException caught");
}
