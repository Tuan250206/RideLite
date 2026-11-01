using System.Text.Json;
using PaymentService.Domain.Entities;

namespace PaymentService.Application.Events;

// Dựng event từ chính document payment, để nơi đổi trạng thái cũng là nơi tạo event.
public static class PaymentEventFactory
{
    // Dùng chung cho cả lúc ghi (serialize) và lúc worker đọc lại (deserialize).
    // Serialize và deserialize PHẢI cùng options, nếu không sẽ đọc ra object rỗng.
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static PendingPaymentEvent ForSuccess(Payments payment) => Build(
        nameof(PaymentCompletedEvent),
        new PaymentCompletedEvent
        {
            TripId = payment.TripId,
            PaymentId = payment.PaymentId,
            RiderId = payment.RiderId,
            DriverId = payment.DriverId.ToString(),
            Amount = payment.Amount,
            PaidAt = DateTime.UtcNow
        });

    public static PendingPaymentEvent ForFailed(Payments payment, string reason) => Build(
        nameof(PaymentFailedEvent),
        new PaymentFailedEvent
        {
            TripId = payment.TripId,
            RiderId = payment.RiderId,
            Amount = payment.Amount,
            Reason = reason,
            FailedAt = DateTime.UtcNow
        });

    public static PendingPaymentEvent ForRefunded(Payments payment) => Build(
        nameof(PaymentRefundedEvent),
        new PaymentRefundedEvent
        {
            TripId = payment.TripId,
            PaymentId = payment.PaymentId,
            RiderId = payment.RiderId,
            DriverId = payment.DriverId.ToString(),
            Amount = payment.Amount,
            RefundedAt = DateTime.UtcNow
        });

    private static PendingPaymentEvent Build(string eventType, object payload) => new()
    {
        EventType = eventType,
        Payload = JsonSerializer.Serialize(payload, JsonOptions)
    };
}