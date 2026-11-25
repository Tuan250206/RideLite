using System.Diagnostics;
using MassTransit;
using NotificationService.Services;
using PaymentService.Application.Events;
using SwiftRide.Events;

namespace NotificationService.Consumers;

public class PaymentEventConsumer(INotificationSender sender) : IConsumer<PaymentCompletedEvent>
{
    public Task Consume(ConsumeContext<PaymentCompletedEvent> context)
    {
        var msg = context.Message;
        return sender.SendToUserAsync(
            msg.RiderId.ToString(),
            "Thanh toán thành công",
            $"Bạn đã thanh toán {msg.Amount:N0} VND cho chuyến {msg.TripId}.",
            NotificationIds.From("payment-completed", msg.TripId, msg.PaymentId.ToString()),
            context.CorrelationId?.ToString() ?? Activity.Current?.TraceId.ToString(),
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
            $"Không thể trừ {msg.Amount:N0} VND cho chuyến {msg.TripId}: {msg.Reason}",
            NotificationIds.From("payment-failed", msg.TripId, msg.FailedAt.Ticks.ToString()),
            context.CorrelationId?.ToString() ?? Activity.Current?.TraceId.ToString(),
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
            context.CorrelationId?.ToString() ?? Activity.Current?.TraceId.ToString(),
            context.CancellationToken);
    }
}

public class PaymentSettledEventConsumer(INotificationSender sender) : IConsumer<PaymentSettledEvent>
{
    public Task Consume(ConsumeContext<PaymentSettledEvent> context)
    {
        var msg = context.Message;
        return sender.SendToUserAsync(
            msg.RiderId,
            msg.IsSuccess ? "Thanh toán thành công" : "Thanh toán thất bại",
            msg.IsSuccess
                ? $"Bạn đã thanh toán {msg.Amount:C}. Cảm ơn bạn!"
                : "Có lỗi xảy ra khi trừ tiền, vui lòng kiểm tra lại phương thức thanh toán.",
            context.MessageId,
            context.CorrelationId?.ToString() ?? Activity.Current?.TraceId.ToString(),
            context.CancellationToken);
    }
}
