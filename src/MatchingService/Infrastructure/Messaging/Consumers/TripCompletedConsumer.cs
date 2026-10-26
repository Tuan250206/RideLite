using MassTransit;
using MatchingService.Application.Interfaces;
using SwiftRide.Events;

namespace MatchingService.Infrastructure.Messaging.Consumers;

public class TripCompletedConsumer : IConsumer<TripCompletedEvent>
{
    private readonly IDriverRepository _driverRepository;
    private readonly ILogger<TripCompletedConsumer> _logger;

    public TripCompletedConsumer(IDriverRepository driverRepository, ILogger<TripCompletedConsumer> logger)
    {
        _driverRepository = driverRepository;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<TripCompletedEvent> context)
    {
        var message = context.Message;
        _logger.LogInformation("============================================");
        _logger.LogInformation("[MatchingService] CẬP NHẬT TÀI XẾ RẢNH SAU KHI HOÀN THÀNH CHUYẾN!");
        _logger.LogInformation("Trip ID: {TripId} | Driver ID: {DriverId}", message.TripId, message.DriverId);

        // Chuyển trạng thái tài xế lại thành RẢNH (true)
        await _driverRepository.UpdateDriverAvailabilityAsync(message.DriverId, true);

        _logger.LogInformation("-> [SUCCESS] Tài xế {DriverId} đã RẢNH trở lại để nhận chuyến mới!", message.DriverId);
        _logger.LogInformation("============================================");
    }
}