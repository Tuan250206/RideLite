using System.Diagnostics;
using MassTransit;
using NotificationService.Services;
using PaymentService.Application.Events;

namespace NotificationService.Consumers;

public class PaymentEventConsumer : IConsumer<PaymentCompletedEvent>
{
    private readonly INotificationSender _notificationSender;

    public PaymentEventConsumer(INotificationSender notificationSender)
        => _notificationSender = notificationSender;

    public Task Consume(ConsumeContext<PaymentCompletedEvent> context)
    {
        var msg = context.Message;

        return _notificationSender.SendToUserAsync(
            msg.RiderId.ToString(),
            "Thanh toán thành công",
            $"Bạn đã thanh toán {msg.Amount:N0} VND cho chuyến {msg.TripId}.",
            context.MessageId,
            context.CorrelationId?.ToString() ?? Activity.Current?.TraceId.ToString(),
            context.CancellationToken);
    }
}

public class PaymentFailedEventConsumer : IConsumer<PaymentFailedEvent>
{
    private readonly INotificationSender _notificationSender;

    public PaymentFailedEventConsumer(INotificationSender notificationSender)
        => _notificationSender = notificationSender;

    public Task Consume(ConsumeContext<PaymentFailedEvent> context)
    {
        var msg = context.Message;

        return _notificationSender.SendToUserAsync(
            msg.RiderId.ToString(),
            "Thanh toán thất bại",
            $"Không thể trừ {msg.Amount:N0} VND cho chuyến {msg.TripId}: {msg.Reason}",
            context.MessageId,
            context.CorrelationId?.ToString() ?? Activity.Current?.TraceId.ToString(),
            context.CancellationToken);
    }
}