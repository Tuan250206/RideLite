namespace SwiftRide.Events;

public class TripCreatedEvent
{
    public Guid TripId { get; set; }
    public string RiderId { get; set; } = string.Empty;
    public string PickupLocation { get; set; } = string.Empty;
    public string DropoffLocation { get; set; } = string.Empty;
}