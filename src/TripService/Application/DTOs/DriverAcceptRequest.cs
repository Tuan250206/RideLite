namespace TripService.Application.DTOs;

public class DriverAcceptRequest
{
    public Guid TripId { get; set; }
    public string DriverId { get; set; } = string.Empty;
}
