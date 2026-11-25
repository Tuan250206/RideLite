namespace PaymentService.Application.Events;

public class PayoutCompletedEvent
{
    public Guid TripId { get; set; }
    public Guid PaymentId { get; set; }
}