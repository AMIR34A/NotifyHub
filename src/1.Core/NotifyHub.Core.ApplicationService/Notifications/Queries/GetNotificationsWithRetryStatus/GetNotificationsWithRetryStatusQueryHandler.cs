using MediatR;
using NotifyHub.Core.Contracts.Data.Notifications;
using NotifyHub.Core.Domain.Notifications;
using NotifyHub.Core.RequestResponse.Notifications.Queries.GetNotificationsWithRetryStatus;
using NotifyHub.Core.RequestResponse.Notifications.Queries.GetUnprocessedNotifications;

namespace NotifyHub.Core.ApplicationService.Notifications.Queries.GetNotificationsWithRetryStatus;

public class GetNotificationsWithRetryStatusQueryHandler(INotificationRepository notificationRepository) : IRequestHandler<GetNotificationsWithRetryStatusQuery, IEnumerable<Notification>>
{
    public async Task<IEnumerable<Notification>> Handle(GetNotificationsWithRetryStatusQuery request, CancellationToken cancellationToken)
    {
        return await notificationRepository.GetNotificationsWithRetryStatus(request.PageSize, cancellationToken);
    }
}