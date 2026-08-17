using Microsoft.EntityFrameworkCore;
using NotifyHub.Core.Contracts.Data.Notifications;
using NotifyHub.Core.Domain.Notifications;
using NotifyHub.Infrastructure.Data.SqlServer.Base;

namespace Notify.Infrastructure.Data.Repositories;

public class NotificationRepository : BaseRepository<Notification, NotifyHubDbContext, Guid>, INotificationRepository
{
    public NotificationRepository(NotifyHubDbContext dbContext) : base(dbContext)
    {
    }

    public async Task<IEnumerable<Notification>> GetUnprocessedNotifications(int size, CancellationToken cancellationToken)
    {
        var claimedIds = await _dbContext.Database
            .SqlQuery<Guid>($@"
                UPDATE TOP ({size}) n
                SET n.Status = {Enum.GetName(Status.Processing)},
                    n.ClaimedBy = {$"{Environment.MachineName} - {Environment.ProcessId}"}
                OUTPUT inserted.Id
                FROM Notifications n WITH (READPAST)
                WHERE n.Status = {Enum.GetName(Status.InQueue)}").ToListAsync();

        return await (from notification in _dbContext.Notifications
                      join id in claimedIds on notification.Id equals id
                      select notification)
                      .Include(n => n.Parameters)
                      .ToListAsync(cancellationToken);

    }

    public async Task<IEnumerable<Notification>> GetNotificationsWithRetryStatus(int size, CancellationToken cancellationToken)
    {
        var claimedIds = await _dbContext.Database
            .SqlQuery<Guid>($@"
                UPDATE TOP ({size}) n
                SET n.Status = {Enum.GetName(Status.Processing)},
                    n.ClaimedBy = {$"{Environment.MachineName} - {Environment.ProcessId}"}
                OUTPUT inserted.Id
                FROM Notifications n WITH (READPAST)
                WHERE n.Status = {Enum.GetName(Status.Retry)}").ToListAsync();

        return await (from notification in _dbContext.Notifications
                      join id in claimedIds on notification.Id equals id
                      select notification)
                      .Include(n => n.Parameters)
                      .ToListAsync(cancellationToken);
    }
}