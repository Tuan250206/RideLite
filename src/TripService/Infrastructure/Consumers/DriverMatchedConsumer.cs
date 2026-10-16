using MassTransit;
using SwiftRide.Events;
using TripService.Application.Interfaces;

namespace TripService.Infrastructure.Consumers;

public class DriverMatchedConsumer : IConsumer<DriverMatchedEvent>
{
    private readonly ITripRepository _tripRepository;
    private readonly ILogger<DriverMatchedConsumer> _logger;

    public DriverMatchedConsumer(
        ITripRepository tripRepository,
        ILogger<DriverMatchedConsumer> logger)
    {
        _tripRepository = tripRepository;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<DriverMatchedEvent> context)
    {
        var eventData = context.Message;

        if (string.IsNullOrWhiteSpace(eventData.DriverId))
        {
            _logger.LogError("DriverId rỗng cho chuyến {TripId}", eventData.TripId);
            return;
        }

        var trip = await _tripRepository.GetByIdAsync(eventData.TripId);

        if (trip is null)
        {
            _logger.LogWarning("Không tìm thấy chuyến đi {TripId}", eventData.TripId);
            return;
        }

        if (trip.Status != "Requested")
        {
            _logger.LogWarning(
                "Bỏ qua lời mời tài xế cho chuyến {TripId} ở trạng thái {Status}",
                eventData.TripId,
                trip.Status);
            return;
        }

        // Đổi trạng thái sang Accepted chuẩn State Pattern và gán DriverId
        trip.AcceptTrip(eventData.DriverId);

        await _tripRepository.UpdateAsync(trip);
        await _tripRepository.SaveChangesAsync();

        _logger.LogInformation(
            "Đã ghép thành công chuyến {TripId} cho tài xế {DriverId}",
            eventData.TripId,
            eventData.DriverId);
    }
}