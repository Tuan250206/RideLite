namespace PaymentService.Application.Events;

public class PaymentCompletedEvent
{
    public Guid TripId { get; set; }
    public Guid PaymentId { get; set; }
    public Guid RiderId { get; set; }
    public string DriverId { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime PaidAt { get; set; } = DateTime.UtcNow;
}
