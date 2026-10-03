using MassTransit;
using MatchingService.Services;
using SwiftRide.Events;

namespace MatchingService.Consumers;

public class TripCreatedConsumer : IConsumer<TripCreatedEvent>
{
    private readonly MongoDbService _mongoDbService;
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ILogger<TripCreatedConsumer> _logger;

    public TripCreatedConsumer(
        MongoDbService mongoDbService,
        IPublishEndpoint publishEndpoint,
        ILogger<TripCreatedConsumer> logger)
    {
        _mongoDbService = mongoDbService;
        _publishEndpoint = publishEndpoint;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<TripCreatedEvent> context)
    {
        var message = context.Message;

        _logger.LogInformation("============================================");
        _logger.LogInformation(
            "[MatchingService] Xử lý TripCreatedEvent | TripId: {TripId} | Lat: {Lat}, Lng: {Lng}",
            message.TripId, message.PickupLatitude, message.PickupLongitude);

        // Tìm tài xế GẦN NHẤT đang rảnh
        var driver = await _mongoDbService.FindNearestDriverAsync(
            message.PickupLatitude,
            message.PickupLongitude);

        if (driver is not null)
        {
            // Khóa tài xế → Busy
            await _mongoDbService.UpdateDriverAvailabilityAsync(driver.DriverId, false);

            _logger.LogInformation(
                "-> Tìm thấy tài xế gần nhất: {DriverName} ({DriverId})",
                driver.FullName, driver.DriverId);

            await _publishEndpoint.Publish(new DriverMatchedEvent
            {
                TripId = message.TripId,
                DriverId = driver.DriverId,
                DriverName = driver.FullName
            });
        }
        else
        {
            _logger.LogWarning("-> [WARNING] Không tìm thấy tài xế rảnh gần điểm đón!");

            await _publishEndpoint.Publish(new NoDriverAvailableEvent
            {
                TripId = message.TripId
            });
        }

        _logger.LogInformation("============================================");
    }
}