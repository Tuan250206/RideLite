using System.Diagnostics;
using MassTransit;
using NotificationService.Services;
using PaymentService.Application.Events;
using SwiftRide.Events;

namespace NotificationService.Consumers;

public class PaymentCompletedEventConsumer(INotificationSender sender) : IConsumer<PaymentCompletedEvent>
{
    public Task Consume(ConsumeContext<PaymentCompletedEvent> context)
    {
        var msg = context.Message;
        return sender.SendToUserAsync(
            msg.RiderId.ToString(),
            "Thanh toán thành công",
            $"Bạn đã thanh toán {msg.Amount:N0} cho chuyến đi. Cảm ơn bạn!",
            NotificationIds.From("payment-completed", msg.TripId, msg.PaymentId.ToString()),
            Activity.Current?.TraceId.ToString() ?? context.CorrelationId?.ToString(),
            context.CancellationToken);
    }
}

public class PaymentFailedEventConsumer(INotificationSender sender) : IConsumer<PaymentFailedEvent>
{
    public Task Consume(ConsumeContext<PaymentFailedEvent> context)
    {
        var msg = context.Message;
        return sender.SendToUserAsync(
            msg.RiderId.ToString(),
            "Thanh toán thất bại",
            $"Không thể thanh toán chuyến đi: {msg.Reason}",
            NotificationIds.From("payment-failed", msg.TripId, msg.FailedAt.Ticks.ToString()),
            Activity.Current?.TraceId.ToString() ?? context.CorrelationId?.ToString(),
            context.CancellationToken);
    }
}

public class PaymentRefundedEventConsumer(INotificationSender sender) : IConsumer<PaymentRefundedEvent>
{
    public Task Consume(ConsumeContext<PaymentRefundedEvent> context)
    {
        var msg = context.Message;
        return sender.SendToUserAsync(
            msg.RiderId.ToString(),
            "Đã hoàn tiền",
            $"Bạn đã được hoàn {msg.Amount:N0} cho chuyến đi.",
            NotificationIds.From("payment-refunded", msg.TripId, msg.PaymentId.ToString()),
            Activity.Current?.TraceId.ToString() ?? context.CorrelationId?.ToString(),
            context.CancellationToken);
    }
}

public class PaymentEventConsumer : IConsumer<PaymentSettledEvent>
{
    private readonly INotificationSender _notificationSender;

    public PaymentEventConsumer(INotificationSender notificationSender)
    {
        _notificationSender = notificationSender;
    }

    public async Task Consume(ConsumeContext<PaymentSettledEvent> context)
    {
        var msg = context.Message;

        if (msg.IsSuccess)
        {
            await _notificationSender.SendToUserAsync(
                msg.RiderId,
                "Thanh toán thành công",
                $"Bạn đã thanh toán {msg.Amount:C}. Cảm ơn bạn!",
                context.MessageId,
                context.CorrelationId?.ToString() ?? Activity.Current?.TraceId.ToString(),
                context.CancellationToken);
        }
        else
        {
            await _notificationSender.SendToUserAsync(
                msg.RiderId,
                "Thanh toán thất bại",
                "Có lỗi xảy ra khi trừ tiền, vui lòng kiểm tra lại phương thức thanh toán.",
                context.MessageId,
                context.CorrelationId?.ToString() ?? Activity.Current?.TraceId.ToString(),
                context.CancellationToken);
        }
    }
}