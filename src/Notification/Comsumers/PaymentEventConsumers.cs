using System.Diagnostics;
using MassTransit;
using NotificationService.Services;
using SwiftRide.Events;

namespace NotificationService.Consumers;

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