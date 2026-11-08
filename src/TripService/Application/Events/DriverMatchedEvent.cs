namespace SwiftRide.Events;

public class DriverMatchedEvent
{
    public Guid TripId { get; set; }
    public string RiderId { get; set; } = string.Empty;
    public string DriverId { get; set; } = string.Empty;
    public string DriverName { get; set; } = string.Empty;

    public decimal Distance { get; set; }
    public decimal EstimatedTime { get; set; }
    public decimal FinalFare { get; set; }
}