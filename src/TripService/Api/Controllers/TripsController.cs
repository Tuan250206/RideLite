using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using TripService.Application.DTOs;
using TripService.Application.Events;
using TripService.Application.Interfaces;
using TripService.Domain;

namespace TripService.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TripsController : ControllerBase
{
    private readonly ITripRepository _tripRepository;

    public TripsController(ITripRepository tripRepository)
    {
        _tripRepository = tripRepository;
    }

    // 1. Rider tạo chuyến đi mới
    [HttpPost]
    public async Task<IActionResult> CreateTrip([FromBody] CreateTripRequest request)
    {
        // Khởi tạo Trip Entity với đúng các thuộc tính mới
        var trip = new Trip(
            request.RiderId,
            request.PickupAddress,
            request.DropoffAddress,
            request.PickupLat,
            request.PickupLng,
            request.DropoffLat,
            request.DropoffLng,
            request.VehicleType, // Enum chọn loại xe
            distance: 0,        // Sẽ do MatchingService tính sau
            estimatedTime: 0,   // Sẽ do MatchingService tính sau
            finalFare: 0        // Sẽ do MatchingService tính sau
        );

        await _tripRepository.AddAsync(trip);

        // Tạo Outbox Event lưu cùng DB Transaction
        var tripCreatedEvent = new TripCreatedEvent
        {
            TripId = trip.TripId,
            RiderId = trip.RiderId,
            PickupLat = trip.PickupLat,
            PickupLng = trip.PickupLng,
            DropoffLat = trip.DropoffLat,
            DropoffLng = trip.DropoffLng,
            VehicleType = trip.VehicleType
        };

        var outbox = new TripOutbox("TripCreated", JsonSerializer.Serialize(tripCreatedEvent));
        
        // Save changes cả Trip và Outbox Event
        await _tripRepository.SaveChangesAsync();

        return Ok(new { message = "Tạo chuyến đi thành công", tripId = trip.TripId });
    }

    // 2. Lấy thông tin chuyến đi theo TripId
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetTripById(Guid id)
    {
        var trip = await _tripRepository.GetByIdAsync(id);
        if (trip == null) return NotFound("Không tìm thấy chuyến đi.");

        var response = new TripResponseDto
        {
            TripId = trip.TripId,
            RiderId = trip.RiderId,
            DriverId = trip.DriverId,
            PickupAddress = trip.PickupAddress,
            DropoffAddress = trip.DropoffAddress,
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

        return Ok(response);
    }
}