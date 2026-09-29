using TripService.Domain;

namespace TripService.Application.DTOs;
//DTO tiếp nhận thông tin người dùng gửi lên khi nhấn "Đặt xe". Nhận đúng VehicleType (Enum) và đầy đủ tọa độ/địa chỉ
public class CreateTripRequest
{
    public Guid RiderId { get; set; }
    public string PickupAddress { get; set; } = string.Empty;
    public string DropoffAddress { get; set; } = string.Empty;
    public decimal PickupLat { get; set; }
    public decimal PickupLng { get; set; }
    public decimal DropoffLat { get; set; }
    public decimal DropoffLng { get; set; }
    
    // Enum loại xe rider chọn (Bike = 1, Car4 = 2, Car7 = 3)
    public VehicleType VehicleType { get; set; } 
}