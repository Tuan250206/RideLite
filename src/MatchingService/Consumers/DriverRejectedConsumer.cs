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

        if (!_matchingAttemptService.TryAddAttempt(message.TripId, message.DriverId))
        {
            _logger.LogInformation(
                "Bỏ qua sự kiện từ chối trùng lặp cho chuyến {TripId} từ tài xế {DriverId}",
                message.TripId,
                message.DriverId);
            return;
        }

        // Tài xế từ chối nên được trả lại trạng thái AVAILABLE.
        await _mongoDbService.UpdateDriverAvailabilityAsync(
            message.DriverId,
            true);

        var excludedDrivers =
            _matchingAttemptService.GetAttemptedDrivers(
                message.TripId);

        if (excludedDrivers.Count >= _matchingAttemptService.MaxAttempts)
        {
            _logger.LogWarning(
                "[MatchingService] TripId {TripId} đã chạm giới hạn {MaxAttempts} lần từ chối.",
                message.TripId,
                _matchingAttemptService.MaxAttempts);

            await _publishEndpoint.Publish(new NoDriverAvailableEvent
            {
                TripId = message.TripId,
                Reason = $"Đã đạt giới hạn {_matchingAttemptService.MaxAttempts} lần tài xế từ chối."
            });

            _matchingAttemptService.RemoveTrip(message.TripId);
            return;
        }

        // Tìm tài xế tiếp theo; có thể kết thúc sớm nếu không còn tài xế phù hợp.
        var nextDriver =
            await _mongoDbService.FindNearestDriverAsync(
                message.PickupLatitude,
                message.PickupLongitude,
                excludedDrivers);

        if (nextDriver is null)
        {
            _logger.LogWarning(
                "[MatchingService] Không còn tài xế khả dụng trong bán kính tìm kiếm cho TripId: {TripId} sau {AttemptCount}/{MaxAttempts} lần từ chối.",
                message.TripId,
                excludedDrivers.Count,
                _matchingAttemptService.MaxAttempts);

            await _publishEndpoint.Publish(new NoDriverAvailableEvent
            {
                TripId = message.TripId,
                Reason = "Không còn tài xế khả dụng gần điểm đón."
            });

            _matchingAttemptService.RemoveTrip(message.TripId);

            return;
        }

        await _mongoDbService.UpdateDriverAvailabilityAsync(
            nextDriver.DriverId,
            false);

        _logger.LogInformation(
            "[MatchingService] Driver tiếp theo: {DriverName} ({DriverId})",
            nextDriver.FullName,
            nextDriver.DriverId);

        await _publishEndpoint.Publish(new DriverMatchedEvent
        {
            TripId = message.TripId,
            DriverId = nextDriver.DriverId,
            DriverName = nextDriver.FullName
        });
    }
}