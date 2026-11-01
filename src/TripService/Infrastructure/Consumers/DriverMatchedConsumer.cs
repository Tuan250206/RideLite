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

        // 1. Log ngay khi nhận Event để dễ debug
        _logger.LogInformation("==> [TRIP SERVICE] Nhan DriverMatchedEvent | TripId: {TripId} | DriverId: {DriverId}", 
            eventData.TripId, eventData.DriverId);

        if (string.IsNullOrWhiteSpace(eventData.DriverId))
        {
            _logger.LogError("==> [ERROR] DriverId bi rong cho trip {TripId}", eventData.TripId);
            return;
        }

        var trip = await _tripRepository.GetByIdAsync(eventData.TripId);

        if (trip is null)
        {
            _logger.LogWarning("==> [WARN] Khong tim thay TripId {TripId} trong SQL Server", eventData.TripId);
            return;
        }

        // 2. Gán trực tiếp DriverId vào Entity (Tránh bị kẹt bởi State Pattern)
        trip.AssignDriver(eventData.DriverId);

        // trip.AcceptTrip(eventData.DriverId);

        // 3. Cập nhật CSDL
        await _tripRepository.UpdateAsync(trip);
        await _tripRepository.SaveChangesAsync();

        _logger.LogInformation("==> [SUCCESS] Da luu DriverId {DriverId} vao SQL Server cho Trip {TripId}", 
            eventData.DriverId, eventData.TripId);
    }
}