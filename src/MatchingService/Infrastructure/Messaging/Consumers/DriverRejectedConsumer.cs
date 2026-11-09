using MassTransit;
using MatchingService.Application.Interfaces;
using SwiftRide.Events;

namespace MatchingService.Infrastructure.Messaging.Consumers;

public class DriverRejectedConsumer : IConsumer<DriverRejectedEvent>
{
    private readonly IDriverRepository _driverRepository;
    private readonly IMatchingAttemptService _matchingAttemptService;
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ILogger<DriverRejectedConsumer> _logger;

    public DriverRejectedConsumer(
        IDriverRepository driverRepository,
        IMatchingAttemptService matchingAttemptService,
        IPublishEndpoint publishEndpoint,
        ILogger<DriverRejectedConsumer> logger)
    {
        _driverRepository = driverRepository;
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
        await _driverRepository.UpdateDriverAvailabilityAsync(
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
            await _driverRepository.FindNearestDriverAsync(
                message.PickupLatitude,
                message.PickupLongitude,
                message.VehicleType,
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

        await _driverRepository.UpdateDriverAvailabilityAsync(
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
            DriverName = nextDriver.FullName,
            Distance = message.Distance,     
            EstimatedTime = message.EstimatedTime,
            FinalFare = message.FinalFare
        });
    }
}