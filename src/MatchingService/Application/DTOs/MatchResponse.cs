namespace MatchingService.Application.DTOs;

public class MatchResponse
{
    public bool Success { get; set; }

    public string? DriverId { get; set; }

    public string? DriverName { get; set; }

    public string? VehicleType { get; set; }

    public string? LicensePlate { get; set; }

    public string? Message { get; set; }
}