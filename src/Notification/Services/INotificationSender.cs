namespace NotificationService.Services;

public interface INotificationSender
{
    Task SendToUserAsync(
        string userId,
        string title,
        string message,
        Guid? notificationId = null,
        string? correlationId = null,
        CancellationToken cancellationToken = default);

    Task BroadcastToDriversAsync(
        string title,
        string message,
        Guid? notificationId = null,
        string? correlationId = null,
        CancellationToken cancellationToken = default);
}