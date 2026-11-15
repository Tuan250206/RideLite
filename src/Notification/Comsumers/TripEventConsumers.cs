using System.Diagnostics;
using MassTransit;
using NotificationService.Services;
using SwiftRide.Events;

namespace NotificationService.Consumers;

public class TripCreatedEventConsumer : IConsumer<TripCreatedEvent>
{
    private readonly INotificationSender _notificationSender;

    public TripCreatedEventConsumer(INotificationSender notificationSender)
    {
        _notificationSender = notificationSender;
    }

    public async Task Consume(ConsumeContext<TripCreatedEvent> context)
    {
        var msg = context.Message;
        await _notificationSender.BroadcastToDriversAsync(
            "Chuyến đi mới",
            $"Có chuyến đi mới từ {FirstNonEmpty(msg.PickupAddress, msg.PickupLocation)} đến {FirstNonEmpty(msg.DropoffAddress, msg.DropoffLocation)}.",
            NotificationIds.From("trip-created", msg.TripId),
            context.CorrelationId?.ToString() ?? Activity.Current?.TraceId.ToString(),
            context.CancellationToken);
    }

    private static string FirstNonEmpty(string primary, string fallback) =>
        string.IsNullOrWhiteSpace(primary) ? fallback : primary;
}

public class TripServiceCompletedEventConsumer(INotificationSender sender)
    : IConsumer<TripService.Application.Events.TripCompletedEvent>
{
    public Task Consume(ConsumeContext<TripService.Application.Events.TripCompletedEvent> context)
    {
        var msg = context.Message;
        return sender.SendToUserAsync(
            msg.RiderId.ToString(),
            "Chuyến đi hoàn tất",
            "Chuyến đi của bạn đã hoàn tất.",
            NotificationIds.From("trip-completed", msg.TripId),
            Activity.Current?.TraceId.ToString() ?? context.CorrelationId?.ToString(),
            context.CancellationToken);
    }
}

public class DriverMatchedEventConsumer : IConsumer<DriverMatchedEvent>
{
    private readonly INotificationSender _notificationSender;

    public DriverMatchedEventConsumer(INotificationSender notificationSender)
    {
        _notificationSender = notificationSender;
    }

    public async Task Consume(ConsumeContext<DriverMatchedEvent> context)
    {
        var msg = context.Message;
        await _notificationSender.SendToUserAsync(
            msg.RiderId,
            "Đã tìm thấy tài xế",
            $"Tài xế {msg.DriverName} đã nhận chuyến và đang đến.",
            context.MessageId,
            context.CorrelationId?.ToString() ?? Activity.Current?.TraceId.ToString(),
            context.CancellationToken);
    }
}

public class NoDriverAvailableEventConsumer : IConsumer<NoDriverAvailableEvent>
{
    private readonly INotificationSender _notificationSender;

    public NoDriverAvailableEventConsumer(INotificationSender notificationSender)
    {
        _notificationSender = notificationSender;
    }

    public async Task Consume(ConsumeContext<NoDriverAvailableEvent> context)
    {
        var msg = context.Message;
        await _notificationSender.SendToUserAsync(
            msg.RiderId,
            "Không tìm thấy tài xế",
            msg.Reason,
            context.MessageId,
            context.CorrelationId?.ToString() ?? Activity.Current?.TraceId.ToString(),
            context.CancellationToken);
    }
}

public class TripCompletedEventConsumer : IConsumer<TripCompletedEvent>
{
    private readonly INotificationSender _notificationSender;

    public TripCompletedEventConsumer(INotificationSender notificationSender)
    {
        _notificationSender = notificationSender;
    }

    public async Task Consume(ConsumeContext<TripCompletedEvent> context)
    {
        var msg = context.Message;
        await _notificationSender.SendToUserAsync(
            msg.RiderId,
            "Chuyến đi hoàn tất",
            "Chuyến đi của bạn đã hoàn tất.",
            context.MessageId,
            context.CorrelationId?.ToString() ?? Activity.Current?.TraceId.ToString(),
            context.CancellationToken);
    }
}