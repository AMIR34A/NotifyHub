using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NotifyHub.Core.ApplicationService.Notifications.Events;
using NotifyHub.Infrastructure.Services.Mediator.Behaviors;

namespace NotifyHub.Core.ApplicationService;

public static class DependencyInjection
{
    public static IServiceCollection ConfigureApplicationService(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddMediatR(configure =>
        {
            configure.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly);
            configure.AddOpenBehavior(typeof(LogBehavior<,>));
        });

        services.AddHostedService<NotificationReceivedHandler>();

        return services;
    }
}