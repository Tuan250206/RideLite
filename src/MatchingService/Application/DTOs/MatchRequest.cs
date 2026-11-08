namespace MatchingService.Application.DTOs;

using Matching.Domain;

public class MatchRequest
{
    public double PickupLatitude { get; set; }
    public double PickupLongitude { get; set; }
    public VehicleType VehicleType { get; set; }
}