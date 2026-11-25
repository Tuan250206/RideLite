namespace PaymentService.Application.Events;

public class ProcessPayoutCommand
{
    public Guid TripId { get; set; }
    public Guid PaymentId { get; set; }
    public string Method { get; set; } = "WALLET";
}