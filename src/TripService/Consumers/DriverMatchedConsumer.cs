using MassTransit;
using SwiftRide.Events;
using TripService.Services;

namespace TripService.Consumers;

public class DriverMatchedConsumer : IConsumer<DriverMatchedEvent>
{
    private readonly ILogger<DriverMatchedConsumer> _logger;
    private readonly TripMongoDbService _mongoDbService;

    public DriverMatchedConsumer(
        ILogger<DriverMatchedConsumer> logger,
        TripMongoDbService mongoDbService)
    {
        _logger = logger;
        _mongoDbService = mongoDbService;
    }

    public async Task Consume(ConsumeContext<DriverMatchedEvent> context)
    {
        var message = context.Message;
        _logger.LogInformation("============================================");
        _logger.LogInformation("[TripService] NHẬN EVENT MATCH THÀNH CÔNG!");
        _logger.LogInformation("Trip ID: {TripId}", message.TripId);
        _logger.LogInformation("Tài xế: {DriverName} ({DriverId})", message.DriverName, message.DriverId);

        var trip = await _mongoDbService.GetTripByIdAsync(message.TripId);
        if (trip != null)
        {
            // Cập nhật tài xế VÀ chuyển trạng thái sang AcceptedState qua State Pattern
            trip.AcceptTrip(message.DriverId, message.DriverName);

            await _mongoDbService.UpdateTripAsync(trip);

            _logger.LogInformation("-> [MongoDB] Đã lưu Trip {TripId} sang trạng thái ACCEPTED ({Status})!", trip.Id, trip.Status);
        }
        else
        {
            _logger.LogWarning("-> [WARNING] Không tìm thấy TripId {TripId} trong MongoDB!", message.TripId);
        }

        _logger.LogInformation("============================================");
    }
}