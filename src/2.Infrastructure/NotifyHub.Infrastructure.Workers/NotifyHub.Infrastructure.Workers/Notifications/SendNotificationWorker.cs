using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NotifyHub.Core.Contracts.Data.Notifications;
using NotifyHub.Core.Contracts.Factory;
using NotifyHub.Core.RequestResponse.Notifications.Queries.GetUnprocessedNotifications;
using NotifyHub.Shared.Utility.Exceptions;

namespace NotifyHub.Infrastructure.Workers.Notifications;

internal class SendNotificationWorker : BackgroundService
{
    private readonly INotificationSenderFactory _senderFactory;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly ILogger<SendNotificationWorker> _logger;

    public SendNotificationWorker(INotificationSenderFactory senderFactory,
        IServiceScopeFactory serviceScopeFactory,
        ILogger<SendNotificationWorker> logger)
    {
        var factory = serviceScopeFactory.CreateAsyncScope();
        _senderFactory = senderFactory;
        _serviceScopeFactory = serviceScopeFactory;

        _logger = logger;
    }

    protected async override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Processing Notifications started on {workerName} worker", nameof(SendNotificationWorker));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = _serviceScopeFactory.CreateAsyncScope();

                var notificationRepository = scope.ServiceProvider
                    .GetRequiredService<INotificationRepository>();
                var mediator = scope.ServiceProvider
                    .GetRequiredService<IMediator>();

                var query = new GetUnprocessedNotificationsQuery();
                var unprocessedNotifications = await mediator.Send(query, stoppingToken);

                foreach (var notification in unprocessedNotifications)
                {
                    var sender = _senderFactory.CreateAsync(notification.Channel);
                    var result = await sender.SendAsync(notification.GetPreparedMessage(),
                        notification.Data,
                        stoppingToken);

                    if (result.Succeed)
                        notification.Sent();
                    else if (result.ErrorType == ErrorType.Validation)
                        notification.Failed();
                    else
                        notification.Retry();
                }

                await notificationRepository.CommitAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError("Throwed an exception on {workerName} worker with message: {message}", nameof(SendNotificationWorker), ex.Message);
            }

            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Processing Notifications Stopped on {workerName} worker", nameof(SendNotificationWorker));
        return base.StopAsync(cancellationToken);
    }
}