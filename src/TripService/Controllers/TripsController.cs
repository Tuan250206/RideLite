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

    [HttpPost]
    public async Task<IActionResult> CreateTrip(string riderId, string pickup, string dropoff)
    {
        var trip = new Trip(riderId, pickup, dropoff);

        // Lưu vào MongoDB vĩnh viễn
        await _mongoDbService.CreateTripAsync(trip);

        // Bắn Event TripCreatedEvent lên RabbitMQ
        await _publishEndpoint.Publish(new TripCreatedEvent
        {
            TripId = trip.Id,
            RiderId = trip.RiderId,
            PickupLocation = trip.PickupLocation,
            DropoffLocation = trip.DropoffLocation
        });

        return Ok(new { trip.Id, trip.Status, trip.PickupLocation, trip.DropoffLocation });
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetTripById(Guid id)
    {
        var trip = await _mongoDbService.GetTripByIdAsync(id);
        if (trip == null) return NotFound("Không tìm thấy chuyến đi!");

        return Ok(trip);
    }

    // 1. API Bắt đầu chuyến đi
    [HttpPost("{id}/start")]
    public async Task<IActionResult> StartTrip(Guid id)
    {
        var trip = await _mongoDbService.GetTripByIdAsync(id);
        if (trip == null) return NotFound("Không tìm thấy chuyến đi!");

        if (trip.Status != "Matched")
            return BadRequest("Chuyến đi chỉ có thể bắt đầu khi đã được ghép tài xế!");

        trip.StartTrip();
        await _mongoDbService.UpdateTripAsync(trip);

        return Ok(new { Message = "Chuyến đi đã bắt đầu!", trip.Id, trip.Status });
    }

    // 2. API Hoàn thành chuyến đi
    [HttpPost("{id}/complete")]
    public async Task<IActionResult> CompleteTrip(Guid id)
    {
        var trip = await _mongoDbService.GetTripByIdAsync(id);
        if (trip == null) return NotFound("Không tìm thấy chuyến đi!");

        if (trip.Status != "InProgress")
            return BadRequest("Chuyến đi chỉ có thể hoàn thành khi đang chạy (InProgress)!");

        trip.CompleteTrip();
        await _mongoDbService.UpdateTripAsync(trip);

        // Bắn Event thông báo Hoàn thành chuyến để MatchingService giải phóng tài xế
        if (!string.IsNullOrEmpty(trip.DriverId))
        {
            await _publishEndpoint.Publish(new TripCompletedEvent
            {
                TripId = trip.Id,
                RiderId = trip.RiderId,
                DriverId = trip.DriverId
            });
        }

        return Ok(new { Message = "Chuyến đi đã hoàn thành!", trip.Id, trip.Status });
    }
}