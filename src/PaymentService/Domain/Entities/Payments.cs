namespace PaymentService.Domain.Entities;

public class Payments
{
    public Guid PaymentId { get; set; } = Guid.NewGuid();
    public Guid TripId { get; set; }
    public string DriverId { get; set; } = string.Empty; // ID tài xế nhận tiền (cần cho retry)
    public decimal FareAmount { get; set; }          // Tiền cước gốc (chưa gồm tip)
    public decimal TipAmount { get; set; }           // Tiền boa
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = string.Empty; // WALLET, CARD
    public string Status { get; set; } = "PENDING"; // PENDING, SUCCESS, FAILED, REFUNDED
    public string? GatewayTransactionId { get; set; } // ID giao dịch từ cổng thanh toán
    public string IdempotencyKey { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid RiderId { get; set; }                 // người trả tiền (event cần, hiện đang thiếu)
    public int RetryCount { get; set; } = 0; // Đếm số lần đã thử lại
    public DateTime? UpdatedAt { get; set; }
    public List<PendingPaymentEvent> PendingEvents { get; set; } = new();
}