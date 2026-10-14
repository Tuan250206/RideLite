using TripService.Application.Events;
using TripService.Application.Interfaces;

namespace TripService.Infrastructure.Consumers;

public class DriverMatchedConsumer
{
    private readonly ITripRepository _tripRepository;

    public DriverMatchedConsumer(ITripRepository tripRepository)
    {
        _tripRepository = tripRepository;
    }

    public async Task HandleAsync(DriverMatchedEvent eventData)
    {
        var trip = await _tripRepository.GetByIdAsync(eventData.TripId);
        if (trip != null)
        {
            // Chuyển trạng thái chuyến đi sang Accepted và gắn thông tin tài xế + cước phí
            trip.AcceptTrip(eventData.DriverId);
            await _tripRepository.UpdateAsync(trip);
            await _tripRepository.SaveChangesAsync();
        }
    }
}