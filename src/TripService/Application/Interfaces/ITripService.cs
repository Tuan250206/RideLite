using TripService.Application.DTOs;

namespace TripService.Application.Interfaces;

public interface ITripService
{
    Task<TripResponseDto> CreateTripAsync(CreateTripRequest request);
    Task<TripResponseDto?> GetTripByIdAsync(Guid tripId);
}