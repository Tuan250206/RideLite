using Microsoft.AspNetCore.Mvc;
using RabbitMQ.Client;
using System.Text;
using System.Text.Json;
using SwiftRide.Events;

namespace MatchingService.Controllers;

[ApiController]
[Route("test")]
public class TestController : ControllerBase
{
    [HttpPost("trip-created")]
    public async Task<IActionResult> TripCreated()
    {
        var tripId = Guid.Parse("11111111-1111-1111-1111-111111111111");

        var message = new TripCreatedEvent
        {
            TripId = tripId,
            PassengerId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            VehicleType = 0,
            PickupAddress = "Quận 1, TP.HCM",
            DropoffAddress = "Quận 7, TP.HCM",
            PickupLat = 10.8233,
            PickupLng = 106.6302,
            DropoffLat = 10.7800,
            DropoffLng = 106.7000,
            CreatedAt = DateTime.UtcNow
        };

        await PublishRawAsync("tripcreatedevent", message);

        return Ok(new { success = true, message = "TripCreatedEvent published (raw).", tripId });
    }

    [HttpPost("driver-rejected")]
    public async Task<IActionResult> DriverRejected([FromBody] DriverRejectedTestRequest request)
    {
        if (request.TripId == Guid.Empty)
            return BadRequest(new { message = "TripId không hợp lệ." });

        if (string.IsNullOrWhiteSpace(request.DriverId))
            return BadRequest(new { message = "DriverId không được để trống." });

        if (request.PickupLatitude is < -90 or > 90 ||
            request.PickupLongitude is < -180 or > 180)
        {
            return BadRequest(new { message = "Tọa độ điểm đón không hợp lệ." });
        }

        var message = new DriverRejectedEvent
        {
            TripId = request.TripId,
            DriverId = request.DriverId,
            PickupLatitude = request.PickupLatitude,
            PickupLongitude = request.PickupLongitude
        };

        await PublishRawAsync("driverrejectedevent", message);

        return Ok(new
        {
            success = true,
            message = "DriverRejectedEvent published (raw).",
            tripId = request.TripId,
            driverId = request.DriverId
        });
    }

    [HttpPost("trip-completed")]
    public async Task<IActionResult> TripCompleted([FromBody] TripCompletedTestRequest request)
    {
        var tripId = Guid.Parse("11111111-1111-1111-1111-111111111111");

        var message = new TripCompletedEvent
        {
            TripId = tripId,
            DriverId = request.DriverId
        };

        await PublishRawAsync("tripcompletedevent", message);

        return Ok(new
        {
            success = true,
            message = "TripCompletedEvent published (raw).",
            tripId,
            driverId = request.DriverId
        });
    }

    private Task PublishRawAsync(string routingKey, object message)
    {
        var factory = new ConnectionFactory { HostName = "localhost" };

        using var connection = factory.CreateConnection();
        using var channel = connection.CreateModel();

        channel.ExchangeDeclare(
            exchange: "trip_events",
            type: ExchangeType.Topic,
            durable: true);

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));

        channel.BasicPublish(
            exchange: "trip_events",
            routingKey: routingKey,
            basicProperties: null,
            body: body);

        return Task.CompletedTask;
    }
}

public class DriverRejectedTestRequest
{
    public Guid TripId { get; set; }
    public string DriverId { get; set; } = string.Empty;
    public double PickupLatitude { get; set; }
    public double PickupLongitude { get; set; }
}

public class TripCompletedTestRequest
{
    public string DriverId { get; set; } = string.Empty;
}