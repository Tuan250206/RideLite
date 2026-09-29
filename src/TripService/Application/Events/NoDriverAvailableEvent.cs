namespace TripService.Application.Events;

public class NoDriverAvailableEvent
{
    public Guid TripId { get; set; }
    public string Reason { get; set; } = "Không tìm thấy tài xế khả dụng xung quanh.";
}