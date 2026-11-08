namespace SwiftRide.Events;

public class NoDriverAvailableEvent
{
    public Guid TripId { get; set; }
    public string RiderId { get; set; } = string.Empty;
    public string Reason { get; set; } = "Không tìm thấy tài xế khả dụng xung quanh.";

    public decimal Distance { get; set; }
    public decimal EstimatedTime { get; set; }
    public decimal FinalFare { get; set; }
}