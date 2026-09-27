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

    // Quản lý trạng thái thông qua đối tượng State Pattern
    public TripState State { get; private set; } = new RequestedState();

    // Thuộc tính hỗ trợ lấy tên trạng thái hiển thị
    public string Status => State.Name;

    // Constructor rỗng cho ORM / MongoDB
    public Trip() { }

    public Trip(string riderId, string pickupLocation, string dropoffLocation)
    {
        Id = Guid.NewGuid();
        RiderId = riderId;
        PickupLocation = pickupLocation;
        DropoffLocation = dropoffLocation;
        State = new RequestedState();
    }

    public void AssignDriver(string driverId, string driverName)
    {
        DriverId = driverId;
        DriverName = driverName;
    }

    // Các phương thức chuyển đổi trạng thái ủy quyền (delegate) cho State Object
    public void AcceptTrip(string driverId, string driverName)
    {
        State = State.Accept();
        AssignDriver(driverId, driverName);
    }

    public void PickupRider()
    {
        State = State.Pickup();
    }

    public void CompleteTrip()
    {
        State = State.Complete();
    }

    public void CancelTrip()
    {
        State = State.Cancel();
    }
}