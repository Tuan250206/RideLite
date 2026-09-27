using MassTransit;
using Microsoft.AspNetCore.Mvc;
using SwiftRide.Events;
using TripService.Domain;
using TripService.Services;

namespace TripService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TripsController : ControllerBase
{
    private readonly TripMongoDbService _mongoDbService;
    private readonly IPublishEndpoint _publishEndpoint;

    public TripsController(TripMongoDbService mongoDbService, IPublishEndpoint publishEndpoint)
    {
        _mongoDbService = mongoDbService;
        _publishEndpoint = publishEndpoint;
    }

    // 1. API Đặt xe (POST /api/trips)
    [HttpPost]
    public async Task<IActionResult> CreateTrip(string riderId, string pickup, string dropoff)
    {
        var trip = new Trip(riderId, pickup, dropoff);

        await _mongoDbService.CreateTripAsync(trip);

        await _publishEndpoint.Publish(new TripCreatedEvent
        {
            TripId = trip.Id,
            RiderId = trip.RiderId,
            PickupLocation = trip.PickupLocation,
            DropoffLocation = trip.DropoffLocation
        });

        return Ok(new { trip.Id, trip.Status, trip.PickupLocation, trip.DropoffLocation });
    }

    // Lấy thông tin chuyến đi theo ID
    [HttpGet("{id}")]
    public async Task<IActionResult> GetTripById(Guid id)
    {
        var trip = await _mongoDbService.GetTripByIdAsync(id);
        if (trip == null) return NotFound("Không tìm thấy chuyến đi!");

        return Ok(trip);
    }

    // 2. API Tài xế chấp nhận chuyến (POST /api/trips/{id}/accept)
    [HttpPost("{id}/accept")]
    public async Task<IActionResult> AcceptTrip(Guid id, string driverId, string driverName)
    {
        var trip = await _mongoDbService.GetTripByIdAsync(id);
        if (trip == null) return NotFound("Không tìm thấy chuyến đi!");

        try
        {
            trip.AcceptTrip(driverId, driverName);
            await _mongoDbService.UpdateTripAsync(trip);

            return Ok(new { Message = "Tài xế đã nhận chuyến!", trip.Id, trip.Status, trip.DriverId });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    // 3. API Đón khách (POST /api/trips/{id}/pickup)
    [HttpPost("{id}/pickup")]
    public async Task<IActionResult> PickupRider(Guid id)
    {
        var trip = await _mongoDbService.GetTripByIdAsync(id);
        if (trip == null) return NotFound("Không tìm thấy chuyến đi!");

        try
        {
            trip.PickupRider();
            await _mongoDbService.UpdateTripAsync(trip);

            return Ok(new { Message = "Đã đón khách thành công!", trip.Id, trip.Status });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    // 4. API Trả khách / Hoàn thành (POST /api/trips/{id}/dropoff)
    [HttpPost("{id}/dropoff")]
    public async Task<IActionResult> DropoffRider(Guid id)
    {
        var trip = await _mongoDbService.GetTripByIdAsync(id);
        if (trip == null) return NotFound("Không tìm thấy chuyến đi!");

        try
        {
            trip.CompleteTrip();
            await _mongoDbService.UpdateTripAsync(trip);

            if (!string.IsNullOrEmpty(trip.DriverId))
            {
                await _publishEndpoint.Publish(new TripCompletedEvent
                {
                    TripId = trip.Id,
                    DriverId = trip.DriverId
                });
            }

            return Ok(new { Message = "Chuyến đi đã hoàn thành!", trip.Id, trip.Status });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
    }
}