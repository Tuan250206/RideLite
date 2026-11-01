namespace PaymentService.Application.Events;

// Phát ra khi một giao dịch đã thanh toán được hoàn tiền thành công,
// để TripService và các bên liên quan biết khoản tiền đã trả lại cho khách.
public class PaymentRefundedEvent
{
    public Guid TripId { get; set; }
    public Guid PaymentId { get; set; }
    public Guid RiderId { get; set; }
    public string DriverId { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime RefundedAt { get; set; } = DateTime.UtcNow;
}
