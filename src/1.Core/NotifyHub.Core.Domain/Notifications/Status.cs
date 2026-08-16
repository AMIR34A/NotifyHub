namespace NotifyHub.Core.Domain.Notifications;

public enum Status : byte
{
    InQueue = 0,
    Processing = 1,
    Sent = 2,
    Delivered = 3,
    Retry = 4,
    Failed = 5
}