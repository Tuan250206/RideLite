using TripService.Application.DTOs;
using TripService.Application.Interfaces;
using TripService.Domain;

namespace TripService.Application.Services;

public class TripService : ITripService
{
    private readonly ITripRepository _tripRepository;

    public TripService(ITripRepository tripRepository)
    {
        _tripRepository = tripRepository;
    }

    public async Task<TripResponseDto> CreateTripAsync(CreateTripRequest request)
    {
        // Khởi tạo Entity Trip bằng Constructor chuẩn của Domain
        var trip = new Trip(
            request.RiderId,
            request.PickupAddress,
            request.DropoffAddress,
            request.PickupLat,
            request.PickupLng,
            request.DropoffLat,
            request.DropoffLng,
            request.VehicleType,
            distance: 0,
            estimatedTime: 0,
            finalFare: 0
        );

        // Lưu vào CSDL thông qua Repository (đã bao gồm tự ghi Outbox Event)
        await _tripRepository.AddAsync(trip);
        await _tripRepository.SaveChangesAsync();

        return MapToDto(trip);
    }

    public async Task<TripResponseDto?> GetTripByIdAsync(Guid tripId)
    {
        var trip = await _tripRepository.GetByIdAsync(tripId);
        if (trip == null) return null;

        return MapToDto(trip);
    }

    private static TripResponseDto MapToDto(Trip trip)
    {
        return new TripResponseDto
        {
            TripId = trip.TripId,
            RiderId = trip.RiderId,
            DriverId = trip.DriverId,
            PickupAddress = trip.PickupAddress,
            DropoffAddress = trip.DropoffAddress,
            PickupLat = trip.PickupLat,
            PickupLng = trip.PickupLng,
            DropoffLat = trip.DropoffLat,
            DropoffLng = trip.DropoffLng,
            VehicleType = trip.VehicleType.ToString(),
            Status = trip.Status,
            Distance = trip.Distance,
            EstimatedTime = trip.EstimatedTime,
            FinalFare = trip.FinalFare,
            CancellationReason = trip.CancellationReason,
            Rating = trip.Rating,
            CreatedAt = trip.CreatedAt,
            CompletedAt = trip.CompletedAt
        };
    }
}