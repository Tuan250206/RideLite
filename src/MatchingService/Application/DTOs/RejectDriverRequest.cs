namespace MatchingService.Application.DTOs;

using Matching.Domain;

public class RejectDriverRequest
{
    public Guid TripId { get; set; }
    public string DriverId { get; set; } = string.Empty;
    public double PickupLatitude { get; set; }
    public double PickupLongitude { get; set; }

    public VehicleType VehicleType { get; set; }

    public decimal Distance { get; set; }
    public decimal EstimatedTime { get; set; }
    public decimal FinalFare { get; set; }
}
