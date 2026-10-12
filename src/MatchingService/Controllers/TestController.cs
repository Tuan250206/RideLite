using MassTransit;
using Microsoft.AspNetCore.Mvc;
using SwiftRide.Events;

namespace MatchingService.Controllers;

[ApiController]
[Route("test")]
public class TestController : ControllerBase
{
    private readonly IPublishEndpoint _publishEndpoint;

    public TestController(IPublishEndpoint publishEndpoint)
    {
        _publishEndpoint = publishEndpoint;
    }

    // ================================
    // TEST DRIVER REJECTED
    // ================================
    [HttpPost("driver-rejected")]
    public async Task<IActionResult> DriverRejected(
        [FromBody] DriverRejectedTestRequest request)
    {
        var tripId = Guid.Parse(
            "11111111-1111-1111-1111-111111111111");

        await _publishEndpoint.Publish(new DriverRejectedEvent
        {
            TripId = tripId,
            DriverId = request.DriverId,
            PickupLatitude = 10.8233,
            PickupLongitude = 106.6302
        });

        return Ok(new
        {
            success = true,
            message = "DriverRejectedEvent published.",
            tripId,
            driverId = request.DriverId
        });
    }

    // ================================
    // TEST TRIP COMPLETED
    // ================================
    [HttpPost("trip-completed")]
    public async Task<IActionResult> TripCompleted(
        [FromBody] TripCompletedTestRequest request)
    {
        var tripId = Guid.Parse(
            "11111111-1111-1111-1111-111111111111");

        await _publishEndpoint.Publish(new TripCompletedEvent
        {
            TripId = tripId,
            DriverId = request.DriverId
        });

        return Ok(new
        {
            success = true,
            message = "TripCompletedEvent published.",
            tripId,
            driverId = request.DriverId
        });
    }
}

// ================================
// REQUEST: DRIVER REJECTED
// ================================
public class DriverRejectedTestRequest
{
    public string DriverId { get; set; } = string.Empty;
}

// ================================
// REQUEST: TRIP COMPLETED
// ================================
public class TripCompletedTestRequest
{
    public string DriverId { get; set; } = string.Empty;
}