using TripService.Domain;

namespace SwiftRide.Events;//Do TripService phát ra ngay khi tạo chuyến ở trạng thái Requested. Event này giúp MatchingService nhận diện được loại xe rider yêu cầu để quét vị trí tài xế phù hợp trên MongoDB
public class TripCreatedEvent
{
    public Guid TripId { get; set; }
    public Guid RiderId { get; set; }
    public string PickupAddress { get; set; } = string.Empty;
    public string DropoffAddress { get; set; } = string.Empty;
    public decimal PickupLat { get; set; }
    public decimal PickupLng { get; set; }
    public decimal DropoffLat { get; set; }
    public decimal DropoffLng { get; set; }
    
    // Gửi loại xe truyền từ Enum sang dạng chuỗi/int
    public VehicleType VehicleType { get; set; } 
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}