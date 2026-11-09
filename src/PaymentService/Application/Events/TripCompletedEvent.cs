namespace SwiftRide.Events;

public class TripCompletedEvent
{
    public Guid TripId { get; set; }
    public Guid RiderId { get; set; }
    public string DriverId { get; set; } = string.Empty;
    public decimal FinalFare { get; set; }
    public string PaymentMethod { get; set; } = "WALLET";
    public string? PaymentToken { get; set; }
    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
}
