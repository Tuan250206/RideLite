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
        _logger.LogInformation("[MatchingService] Xử lý TripCreatedEvent cho TripId: {TripId}", message.TripId);

        // Tìm tài xế rảnh trong MongoDB
        var availableDrivers = await _mongoDbService.GetAvailableDriversAsync();

        if (availableDrivers != null && availableDrivers.Any())
        {
            // Lấy tài xế đầu tiên từ danh sách
            var availableDriver = availableDrivers.First();

            // Khoá trạng thái tài xế sang BẬN
            await _mongoDbService.UpdateDriverAvailabilityAsync(availableDriver.DriverId, false);

            _logger.LogInformation("-> Tìm thấy tài xế: {DriverName} ({DriverId})", availableDriver.Name, availableDriver.DriverId);

            // Bắn event ghép thành công
            await _publishEndpoint.Publish(new DriverMatchedEvent
            {
                TripId = message.TripId,
                RiderId = message.RiderId,
                DriverId = availableDriver.DriverId,
                DriverName = availableDriver.Name
            });
        }
        else
        {
            _logger.LogWarning("-> [WARNING] KHÔNG TÌM THẤY TÀI XẾ RẢNH NÀO!");

            // Bắn event báo không tìm thấy tài xế
            await _publishEndpoint.Publish(new NoDriverAvailableEvent
            {
                TripId = message.TripId,
                RiderId = message.RiderId
            });
        }

        _logger.LogInformation("============================================");
    }
}