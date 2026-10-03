using MassTransit;
using MatchingService.Services;
using SwiftRide.Events;

namespace MatchingService.Consumers;

public class DriverRejectedConsumer : IConsumer<DriverRejectedEvent>
{
    private readonly MongoDbService _mongoDbService;
    private readonly MatchingAttemptService _matchingAttemptService;
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ILogger<DriverRejectedConsumer> _logger;

    public DriverRejectedConsumer(
        MongoDbService mongoDbService,
        MatchingAttemptService matchingAttemptService,
        IPublishEndpoint publishEndpoint,
        ILogger<DriverRejectedConsumer> logger)
    {
        _mongoDbService = mongoDbService;
        _matchingAttemptService = matchingAttemptService;
        _publishEndpoint = publishEndpoint;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<DriverRejectedEvent> context)
    {
        var message = context.Message;

        _logger.LogInformation(
            "[MatchingService] Driver rejected | TripId: {TripId} | DriverId: {DriverId}",
            message.TripId,
            message.DriverId);

        // 1. Lưu driver này vào danh sách đã thử
        _matchingAttemptService.AddAttempt(
            message.TripId,
            message.DriverId);

        // 2. Driver từ chối -> trả lại trạng thái AVAILABLE
        await _mongoDbService.UpdateDriverAvailabilityAsync(
            message.DriverId,
            true);

        var attemptCount =
            _matchingAttemptService.GetAttemptCount(message.TripId);

        _logger.LogInformation(
            "Số lần thử hiện tại: {AttemptCount}/3",
            attemptCount);

        // 3. Đã đạt tối đa 3 lần thử
        if (!_matchingAttemptService.CanTryAgain(message.TripId))
        {
            _logger.LogWarning(
                "[MatchingService] Đã đạt giới hạn retry cho TripId: {TripId}",
                message.TripId);

            await _publishEndpoint.Publish(new NoDriverAvailableEvent
            {
                TripId = message.TripId,
                Reason = "Tất cả tài xế khả dụng đã từ chối chuyến."
            });

            _matchingAttemptService.RemoveTrip(message.TripId);

            return;
        }

        // 4. Lấy danh sách driver đã thử
        var excludedDrivers =
            _matchingAttemptService.GetAttemptedDrivers(
                message.TripId);

        // 5. Tìm driver tiếp theo
        var nextDriver =
            await _mongoDbService.FindNearestDriverAsync(
                message.PickupLatitude,
                message.PickupLongitude,
                excludedDrivers);

        // 6. Không còn driver nào
        if (nextDriver is null)
        {
            _logger.LogWarning(
                "[MatchingService] Không còn driver khả dụng cho TripId: {TripId}",
                message.TripId);

            await _publishEndpoint.Publish(new NoDriverAvailableEvent
            {
                TripId = message.TripId,
                Reason = "Không còn tài xế khả dụng gần điểm đón."
            });

            _matchingAttemptService.RemoveTrip(message.TripId);

            return;
        }

        // 7. Tìm thấy driver tiếp theo -> chuyển BUSY
        await _mongoDbService.UpdateDriverAvailabilityAsync(
            nextDriver.DriverId,
            false);

        _logger.LogInformation(
            "[MatchingService] Driver tiếp theo: {DriverName} ({DriverId})",
            nextDriver.FullName,
            nextDriver.DriverId);

        // 8. Gửi DriverMatchedEvent
        await _publishEndpoint.Publish(new DriverMatchedEvent
        {
            TripId = message.TripId,
            DriverId = nextDriver.DriverId,
            DriverName = nextDriver.FullName
        });
    }
}