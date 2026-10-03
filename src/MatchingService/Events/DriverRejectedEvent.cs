namespace SwiftRide.Events;

public class DriverRejectedEvent
{
    public Guid TripId { get; set; }

    public string DriverId { get; set; } = string.Empty;

    public double PickupLatitude { get; set; }

    public double PickupLongitude { get; set; }
}