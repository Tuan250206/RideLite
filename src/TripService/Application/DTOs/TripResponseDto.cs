namespace TripService.Application.DTOs;
//DTO dùng để trả về thông tin chi tiết chuyến đi cho Client
public class TripResponseDto
{
    public Guid TripId { get; set; }
    public Guid RiderId { get; set; }
    public string? DriverId { get; set; }
    public string PickupAddress { get; set; } = string.Empty;
    public string DropoffAddress { get; set; } = string.Empty;
    public decimal PickupLat { get; set; }
    public decimal PickupLng { get; set; }
    public decimal DropoffLat { get; set; }
    public decimal DropoffLng { get; set; }
    public string VehicleType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public decimal Distance { get; set; }
    public decimal EstimatedTime { get; set; }
    public decimal FinalFare { get; set; }
    public string PaymentMethod { get; set; } = "WALLET";
    public bool PaymentMethodSelected { get; set; }
    public string? CancellationReason { get; set; }
    public int? Rating { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}