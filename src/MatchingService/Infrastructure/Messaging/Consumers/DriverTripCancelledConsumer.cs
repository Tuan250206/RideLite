using MassTransit;
using MatchingService.Application.Interfaces;
using SwiftRide.Events;

namespace MatchingService.Infrastructure.Messaging.Consumers;

public sealed class DriverTripCancelledConsumer : IConsumer<DriverTripCancelledEvent>
{
    private readonly IDriverRepository _driverRepository;
    private readonly IMatchingAttemptService _matchingAttemptService;
    private readonly ILogger<DriverTripCancelledConsumer> _logger;

    public DriverTripCancelledConsumer(
        IDriverRepository driverRepository,
        IMatchingAttemptService matchingAttemptService,
        ILogger<DriverTripCancelledConsumer> logger)
    {
        _driverRepository = driverRepository;
        _matchingAttemptService = matchingAttemptService;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<DriverTripCancelledEvent> context)
    {
        var message = context.Message;

        // Chỉ xử lý trả tài xế về rảnh nếu có truyền DriverId hợp lệ
        if (!string.IsNullOrEmpty(message.DriverId))
        {
            var driver = await _driverRepository.GetDriverByIdAsync(message.DriverId);
            if (driver is not null)
            {
                await _driverRepository.UpdateDriverAvailabilityAsync(message.DriverId, true);
                _logger.LogInformation(
                    "Đã trả tài xế {DriverId} về trạng thái rảnh sau khi hủy chuyến {TripId}",
                    message.DriverId,
                    message.TripId);
            }
            else
            {
                _logger.LogWarning(
                    "Không tìm thấy tài xế {DriverId} sau khi hủy chuyến {TripId}",
                    message.DriverId,
                    message.TripId);
            }
        }

        // RemoveTrip để dọn dẹp bộ nhớ matching (dù có tài xế hay đang tìm kiếm chưa có tài xế)
        _matchingAttemptService.RemoveTrip(message.TripId);

        _logger.LogInformation("Đã dọn dẹp phiên matching cho chuyến bị hủy TripId: {TripId}", message.TripId);
    }
}
