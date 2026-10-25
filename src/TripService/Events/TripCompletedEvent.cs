namespace SwiftRide.Events;

public class TripCompletedEvent
{
    public Guid TripId { get; set; }
    public string RiderId { get; set; } = string.Empty;
    public string DriverId { get; set; } = string.Empty;
}