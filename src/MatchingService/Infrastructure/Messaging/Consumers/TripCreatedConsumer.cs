using MassTransit;
using MatchingService.Application.Interfaces;
using SwiftRide.Events;

namespace MatchingService.Infrastructure.Messaging.Consumers;

public class TripCreatedConsumer : IConsumer<TripCreatedEvent>
{
    private readonly IDriverRepository _driverRepository;
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ILogger<TripCreatedConsumer> _logger;

    public TripCreatedConsumer(
        IDriverRepository driverRepository,
        IPublishEndpoint publishEndpoint,
        ILogger<TripCreatedConsumer> logger)
    {
        _driverRepository = driverRepository;
        _publishEndpoint = publishEndpoint;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<TripCreatedEvent> context)
    {
        var message = context.Message;

        _logger.LogInformation("============================================");
        _logger.LogInformation(
            "[MatchingService] Xử lý TripCreatedEvent | TripId: {TripId} | Lat: {Lat}, Lng: {Lng}",
            message.TripId, message.PickupLat, message.PickupLng);

        // Tìm tài xế GẦN NHẤT đang rảnh
        var driver = await _driverRepository.FindNearestDriverAsync(
            (double)message.PickupLat,
            (double)message.PickupLng);

        if (driver is not null)
        {
            // Khóa tài xế → Busy
            await _driverRepository.UpdateDriverAvailabilityAsync(driver.DriverId, false);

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