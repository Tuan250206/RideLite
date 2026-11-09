using TripService.Application.DTOs;

namespace TripService.Application.Interfaces;

public interface ITripService
{
    Task<TripResponseDto> CreateTripAsync(CreateTripRequest request);
    Task<TripResponseDto?> GetTripByIdAsync(Guid tripId);
    Task SelectPaymentMethodAsync(Guid tripId, string paymentMethod, string? paymentToken);
    Task AcceptTripAsync(Guid tripId, string driverId);
    Task PickupTripAsync(Guid tripId, string driverId);
    Task CompleteTripAsync(Guid tripId, int? rating);
    Task RateTripAsync(Guid tripId, int rating);
}