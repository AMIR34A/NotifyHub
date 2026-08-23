using NotifyHub.Core.ApplicationService;
using NotifyHub.Infrastructure.Services;
using NotifyHub.Infrastructure.Workers;
using NotifyHub.Shared.Utility.AppSettings;
using Serilog;

namespace NotifyHub.Endpoint.WebAPI;

public static class DependencyInjection
{
    public static IServiceCollection ConfigureApplication(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AppSettings>(configuration.GetSection("AppSettings"));

        services.AddSerilog(configure =>
        {
            configure.ReadFrom.Configuration(configuration)
            .WriteTo.Console()
            .WriteTo.MongoDBBson(configure =>
            {
                configure.SetCollectionName("Logs");
                configure.SetMongoUrl(configuration.GetRequiredSection("ConnectionStrings:MongoUrl").Value!);
                configure.SetExpireTTL(TimeSpan.FromDays(10));
            }).Enrich.WithMachineName()
                .Enrich.WithProcessId()
                .Enrich.WithProcessName();
        });

        services.ConfigureInfrastructure(configuration);
        services.ConfigureApplicationService(configuration);
        services.ConfigureWorkers(configuration);

        return services;
    }
}