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
        if (!Enum.IsDefined(typeof(VehicleType), request.VehicleType))
        {
            return BadRequest(new { message = "Loại xe không hợp lệ." });
        }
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
            PickupLat = trip.PickupLat,
            PickupLng = trip.PickupLng,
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

    [HttpPost("{id:guid}/driver-accept")]
    public async Task<IActionResult> AcceptTrip(
        Guid id,
        [FromBody] DriverAcceptRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.DriverId))
        {
            return BadRequest(new { message = "DriverId không được để trống." });
        }

        var trip = await _tripRepository.GetByIdAsync(id);
        if (trip is null)
        {
            return NotFound(new { message = "Không tìm thấy chuyến đi." });
        }

        if (trip.Status != "Requested")
        {
            return Conflict(new { message = $"Chuyến đang ở trạng thái {trip.Status}." });
        }

        if (!string.Equals(trip.DriverId, request.DriverId, StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(new { message = "Chuyến này không được đề xuất cho tài xế này." });
        }

        trip.AcceptTrip(request.DriverId);
        await _tripRepository.UpdateAsync(trip);
        await _tripRepository.SaveChangesAsync();

        return Ok(new
        {
            message = "Tài xế đã nhận chuyến.",
            tripId = trip.TripId,
            driverId = trip.DriverId,
            status = trip.Status
        });
    }
}