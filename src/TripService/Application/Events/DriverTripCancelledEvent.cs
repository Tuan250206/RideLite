namespace SwiftRide.Events;

public sealed class DriverTripCancelledEvent
{
    public Guid TripId { get; init; }
    public string DriverId { get; init; } = string.Empty;
}
