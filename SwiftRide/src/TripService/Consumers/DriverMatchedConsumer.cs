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

        // Lấy trip từ MongoDB
        var trip = await _mongoDbService.GetTripByIdAsync(message.TripId);
        if (trip != null)
        {
            // Cập nhật thông tin tài xế và chuyển trạng thái sang Matched
            trip.AssignDriver(message.DriverId, message.DriverName);

            // Lưu lại vào MongoDB
            await _mongoDbService.UpdateTripAsync(trip);

            _logger.LogInformation("-> [MongoDB] Đã lưu Trip {TripId} sang trạng thái MATCHED vĩnh viễn!", trip.Id);
        }
        else
        {
            _logger.LogWarning("-> [WARNING] Không tìm thấy TripId {TripId} trong MongoDB!", message.TripId);
        }

        _logger.LogInformation("============================================");
    }
}