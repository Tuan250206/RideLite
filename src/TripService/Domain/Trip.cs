using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace TripService.Domain;

public class Trip
{
    [BsonId]
    [BsonRepresentation(BsonType.String)]
    public Guid Id { get; private set; }

    public string RiderId { get; private set; } = string.Empty;
    public string PickupLocation { get; private set; } = string.Empty;
    public string DropoffLocation { get; private set; } = string.Empty;
    
    public string? DriverId { get; private set; }
    public string? DriverName { get; private set; }
    public string Status { get; private set; } = "Created";

    public Trip(string riderId, string pickupLocation, string dropoffLocation)
    {
        Id = Guid.NewGuid();
        RiderId = riderId;
        PickupLocation = pickupLocation;
        DropoffLocation = dropoffLocation;
    }

    public void AssignDriver(string driverId, string driverName)
    {
        DriverId = driverId;
        DriverName = driverName;
        Status = "Matched";
    }

    public void StartTrip()
    {
        Status = "InProgress";
    }

    public void CompleteTrip()
    {
        Status = "Completed";
    }

    public void CancelTrip()
    {
        Status = "Cancelled";
    }
}