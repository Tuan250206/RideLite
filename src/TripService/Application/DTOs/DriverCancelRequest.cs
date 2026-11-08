using System.ComponentModel.DataAnnotations;

namespace TripService.Application.DTOs;

public sealed record DriverCancelRequest
{
    [Required]
    public required string DriverId { get; init; }
}
