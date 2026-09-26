using MassTransit;
using MatchingService.Services;
using SwiftRide.Events;

namespace MatchingService.Consumers;

public class TripCompletedConsumer : IConsumer<TripCompletedEvent>
{
    private readonly MongoDbService _mongoDbService;
    private readonly ILogger<TripCompletedConsumer> _logger;

    public TripCompletedConsumer(MongoDbService mongoDbService, ILogger<TripCompletedConsumer> logger)
    {
        _mongoDbService = mongoDbService;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<TripCompletedEvent> context)
    {
        var message = context.Message;
        _logger.LogInformation("============================================");
        _logger.LogInformation("[MatchingService] CẬP NHẬT TÀI XẾ RẢNH SAU KHI HOÀN THÀNH CHUYẾN!");
        _logger.LogInformation("Trip ID: {TripId} | Driver ID: {DriverId}", message.TripId, message.DriverId);

        // Chuyển trạng thái tài xế lại thành RẢNH (true)
        await _mongoDbService.UpdateDriverAvailabilityAsync(message.DriverId, true);

        _logger.LogInformation("-> [SUCCESS] Tài xế {DriverId} đã RẢNH trở lại để nhận chuyến mới!", message.DriverId);
        _logger.LogInformation("============================================");
    }
}