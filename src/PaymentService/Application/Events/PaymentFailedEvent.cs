namespace PaymentService.Application.Events;

public class PaymentFailedEvent
{
    public Guid TripId { get; set; }
    public Guid RiderId { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime FailedAt { get; set; } = DateTime.UtcNow;
}
