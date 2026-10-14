namespace TripService.Application.Events;
//Do MatchingService bắn lại TripService sau khi tìm thấy tài xế và tính xong cước phí
public class DriverMatchedEvent
{
    public Guid TripId { get; set; }
    public Guid DriverId { get; set; }
    public decimal FinalFare { get; set; }
    public decimal Distance { get; set; }
    public decimal EstimatedTime { get; set; }
    public DateTime MatchedAt { get; set; } = DateTime.UtcNow;
}