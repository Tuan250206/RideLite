namespace PaymentService.Domain.Entities;

public class Payments
{
    public Guid PaymentId { get; set; } = Guid.NewGuid();
    public Guid TripId { get; set; }
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = string.Empty; // WALLET, CARD
    public string Status { get; set; } = "PENDING"; // PENDING, SUCCESS, FAILED, REFUNDED
    public string IdempotencyKey { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}