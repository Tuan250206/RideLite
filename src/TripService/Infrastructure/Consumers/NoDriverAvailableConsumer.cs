using MassTransit;
using SwiftRide.Events;
using TripService.Application.Interfaces;

namespace TripService.Infrastructure.Consumers;

public class NoDriverAvailableConsumer : IConsumer<NoDriverAvailableEvent>
{
    private readonly ITripRepository _tripRepository;
    private readonly ILogger<NoDriverAvailableConsumer> _logger;

    public NoDriverAvailableConsumer(
        ITripRepository tripRepository,
        ILogger<NoDriverAvailableConsumer> logger)
    {
        _tripRepository = tripRepository;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<NoDriverAvailableEvent> context)
    {
        var message = context.Message;
        var trip = await _tripRepository.GetByIdAsync(message.TripId);

        if (trip is null)
        {
            _logger.LogWarning(
                "Không tìm thấy chuyến {TripId} khi nhận kết quả không có tài xế",
                message.TripId);
            return;
        }

        if (trip.Status is "Completed" or "Cancelled" or "Failed")
        {
            _logger.LogInformation(
                "Bỏ qua kết quả không có tài xế cho chuyến {TripId} ở trạng thái {Status}",
                message.TripId,
                trip.Status);
            return;
        }

        trip.ClearDriverAssignment();
        trip.FailTrip(message.Reason);
        trip.IncrementRetryCount();
        trip.UpdatePricing(message.Distance, message.EstimatedTime, message.FinalFare);

        await _tripRepository.UpdateAsync(trip);
        await _tripRepository.SaveChangesAsync();

        _logger.LogInformation(
            "Đã cập nhật chuyến {TripId} thành Failed: {Reason} | Distance={Distance} | EstimatedTime={EstimatedTime} | FinalFare={FinalFare} | RetryCount={RetryCount}",
            message.TripId,
            message.Reason,
            message.Distance,
            message.EstimatedTime,
            message.FinalFare,
            trip.RetryCount);
    }
}
