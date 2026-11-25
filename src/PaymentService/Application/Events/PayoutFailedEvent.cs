namespace PaymentService.Application.Events;

public class PayoutFailedEvent
{
    public Guid TripId { get; set; }
    public Guid PaymentId { get; set; }
    public string Reason { get; set; } = string.Empty;
}