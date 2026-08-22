using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NotifyHub.Core.Contracts.Services;
using NotifyHub.Core.Domain.Notifications;
using NotifyHub.Core.RequestResponse.Notifications.Commands.Create;
using NotifyHub.Infrastructure.Services.MessageBuses.RabbitMq;

namespace NotifyHub.Core.ApplicationService.Notifications.Events;

internal class NotificationReceivedHandler : RabbitMqConsumer<NotificationReceived>
{
    private readonly IServiceScopeFactory _serviceScopeFactory;

    public NotificationReceivedHandler(IServiceScopeFactory serviceScopeFactory,
        RabbitMqConnectionManager connectionManager,
        IJsonSerializerService jsonSerializerService,
        ILogger<NotificationReceivedHandler> logger) : base(connectionManager, jsonSerializerService, logger)
    {
        _serviceScopeFactory = serviceScopeFactory;
    }

    protected async override Task HandleAsync(Guid messageId, NotificationReceived message, CancellationToken cancellationToken)
    {
        await using var scope = _serviceScopeFactory.CreateAsyncScope();

        var mediator = scope.ServiceProvider
            .GetRequiredService<IMediator>();

        var command = new CreateNotificationCommand(messageId,
            message.Channel,
            message.Message,
            message.Parameters,
            message.Data,
            message.RequestedBy);

        await mediator.Send(command, cancellationToken);
    }
}