using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NotifyHub.Core.Contracts.Data.Notifications;
using NotifyHub.Core.Contracts.Factory;
using NotifyHub.Core.Domain.Notifications;
using NotifyHub.Core.RequestResponse.Notifications.Queries.GetNotificationsWithRetryStatus;
using NotifyHub.Shared.Utility.Exceptions;

namespace NotifyHub.Infrastructure.Workers.Notifications;

internal class RetrySendingNotificationWorker : BackgroundService
{
    private readonly INotificationSenderFactory _senderFactory;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly ILogger<RetrySendingNotificationWorker> _logger;

    public RetrySendingNotificationWorker(INotificationSenderFactory senderFactory,
        IServiceScopeFactory serviceScopeFactory,
        ILogger<RetrySendingNotificationWorker> logger)
    {
        _senderFactory = senderFactory;
        _serviceScopeFactory = serviceScopeFactory;
        _logger = logger;
    }

    protected async override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Processing Notifications started on {workerName} worker", nameof(RetrySendingNotificationWorker));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = _serviceScopeFactory.CreateAsyncScope();

                var notificationRepository = scope.ServiceProvider
                    .GetRequiredService<INotificationRepository>();
                var mediator = scope.ServiceProvider
                    .GetRequiredService<IMediator>();

                var query = new GetNotificationsWithRetryStatusQuery();
                var notificationsWithRetryStatus = await mediator.Send(query, stoppingToken);

                foreach (var notification in notificationsWithRetryStatus)
                {
                    var sender = _senderFactory.CreateAsync(notification.Channel);
                    var result = await sender.SendAsync(notification.GetPreparedMessage(),
                        notification.Data,
                        stoppingToken);

                    if (result.Succeed)
                        notification.Sent();
                    else
                    {
                        if (result.ErrorType == ErrorType.Validation || notification.RetryCount == Notification.MaxRetryCount)
                        {
                            notification.Failed();
                            continue;
                        }

                        notification.IncreaseRetryCount();
                    }
                }

                await notificationRepository.CommitAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError("Throwed an exception on {workerName} worker with message: {message}", nameof(RetrySendingNotificationWorker), ex.Message);
            }

            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Processing Notifications Stopped on {workerName} worker", nameof(RetrySendingNotificationWorker));
        return base.StopAsync(cancellationToken);
    }
}