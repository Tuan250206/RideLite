using System.Diagnostics;
using Microsoft.AspNetCore.SignalR;
using NotificationService.Hubs;
using NotificationService.Models;

namespace NotificationService.Services;

public sealed class SignalRNotificationSender(
    IHubContext<NotificationHub> hubContext,
    INotificationStore notificationStore,
    ILogger<SignalRNotificationSender> logger) : INotificationSender
{
    public Task SendToUserAsync(
        string userId,
        string title,
        string message,
        Guid? notificationId = null,
        string? correlationId = null,
        CancellationToken cancellationToken = default) =>
        SendAsync(userId, userId, title, message, notificationId, correlationId, cancellationToken);

    public Task BroadcastToDriversAsync(
        string title,
        string message,
        Guid? notificationId = null,
        string? correlationId = null,
        CancellationToken cancellationToken = default) =>
        SendAsync("All_Drivers", "All_Drivers", title, message, notificationId, correlationId, cancellationToken);

    private async Task SendAsync(
        string userId,
        string groupName,
        string title,
        string message,
        Guid? notificationId,
        string? correlationId,
        CancellationToken cancellationToken)
    {
        var startedAt = Stopwatch.GetTimestamp();
        var notification = new NotificationRecord
        {
            Id = notificationId ?? Guid.NewGuid(),
            UserId = userId,
            Title = title,
            Message = message,
            CreatedAtUtc = DateTime.UtcNow,
            IsRead = false,
            CorrelationId = correlationId
        };

        try
        {
            if (!await notificationStore.SaveAsync(notification, cancellationToken))
            {
                NotificationTelemetry.NotificationsDuplicate.Add(1);
                logger.LogInformation(
                    "Duplicate notification {NotificationId} skipped.", notification.Id);
                return;
            }

            NotificationTelemetry.NotificationsCreated.Add(1);

            await hubContext.Clients.Group(groupName)
                .SendAsync("ReceiveNotification", title, message, cancellationToken);
            NotificationTelemetry.NotificationsDelivered.Add(1);
            logger.LogInformation("Notification {NotificationId} delivered over SignalR.", notification.Id);
        }
        catch (Exception ex)
        {
            NotificationTelemetry.NotificationsFailed.Add(1);
            logger.LogError(ex, "Failed to process notification {NotificationId}.", notification.Id);
            throw;
        }
        finally
        {
            NotificationTelemetry.NotificationDeliveryDuration.Record(
                Stopwatch.GetElapsedTime(startedAt).TotalSeconds);
        }
    }
}