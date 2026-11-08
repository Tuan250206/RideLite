namespace PaymentService.Domain.Entities;

// Một event đã nằm trong outbox nhưng CHƯA publish. (nghĩa là outbox lưu trước rồi gửi rabbitmq sau)
// Được ghi vào chính document Payments nên việc "đổi trạng thái + phát event"
// là một lệnh ghi duy nhất, không thể lệch nhau.
public class PendingPaymentEvent
{
    public Guid EventId { get; set; } = Guid.NewGuid();
    public string EventType { get; set; } = string.Empty;  // PaymentCompletedEvent | PaymentFailedEvent
    public string Payload { get; set; } = string.Empty;    // JSON của event
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
}