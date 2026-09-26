namespace SwiftRide.Events;

public class TripCompletedEvent
{
    public Guid TripId { get; set; }
    public string DriverId { get; set; } = string.Empty;
}