using NotifyHub.Core.Domain.Notifications;
using NotifyHub.Shared.Utility.Results;

namespace NotifyHub.Core.Contracts.Factory;

public interface INotificationSender
{
    Channel Channel { get; }

    Task<IOperationResult> SendAsync(string message, string payload, CancellationToken cancellationToken);
}