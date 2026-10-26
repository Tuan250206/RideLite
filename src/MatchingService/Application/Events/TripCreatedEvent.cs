using Matching.Domain;

namespace SwiftRide.Events;   // hoặc namespace hiện tại của bạn

public class TripCreatedEvent
{
    public Guid TripId { get; set; }
    public Guid RiderId { get; set; }      // TripService đang gửi RiderId
    public VehicleType VehicleType { get; set; }
    public string PickupAddress { get; set; } = string.Empty;
    public string DropoffAddress { get; set; } = string.Empty;
    public decimal PickupLat { get; set; }      // ← đúng tên
    public decimal PickupLng { get; set; }      // ← đúng tên
    public decimal DropoffLat { get; set; }
    public decimal DropoffLng { get; set; }
    public DateTime CreatedAt { get; set; }
}