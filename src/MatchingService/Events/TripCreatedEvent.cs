namespace SwiftRide.Events;   // hoặc namespace hiện tại của bạn

public class TripCreatedEvent
{
    public Guid TripId { get; set; }
    public Guid PassengerId { get; set; }      // TripService đang gửi PassengerId
    public int VehicleType { get; set; }
    public string PickupAddress { get; set; } = string.Empty;
    public string DropoffAddress { get; set; } = string.Empty;
    public double PickupLat { get; set; }      // ← đúng tên
    public double PickupLng { get; set; }      // ← đúng tên
    public double DropoffLat { get; set; }
    public double DropoffLng { get; set; }
    public DateTime CreatedAt { get; set; }
}