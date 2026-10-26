namespace MatchingService.Application.DTOs;

public class RejectDriverRequest
{
    public Guid TripId { get; set; }
    public string DriverId { get; set; } = string.Empty;
    public double PickupLatitude { get; set; }
    public double PickupLongitude { get; set; }
}
