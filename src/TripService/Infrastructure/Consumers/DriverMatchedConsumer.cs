using MassTransit;
using SwiftRide.Events;
using TripService.Application.Interfaces;

namespace TripService.Infrastructure.Messaging.Consumers;

public class DriverMatchedConsumer : IConsumer<DriverMatchedEvent>
{
    private readonly ITripRepository _tripRepository;

    public DriverMatchedConsumer(ITripRepository tripRepository)
    {
        _tripRepository = tripRepository;
    }

    public async Task Consume(ConsumeContext<DriverMatchedEvent> context)
    {
        var message = context.Message;

        var trip = await _tripRepository.GetByIdAsync(message.TripId);
        if (trip != null)
        {
            // 1. Cập nhật thông tin định giá và khoảng cách vào Trip
            trip.UpdatePricing(message.Distance, message.EstimatedTime, message.FinalFare);
            
            // Matching assigns an offer; only the driver's accept action changes status.
            trip.AssignDriver(message.DriverId);

            await _tripRepository.UpdateAsync(trip);
            await _tripRepository.SaveChangesAsync();
        }
    }
}