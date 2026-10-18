using SwiftRide.Events;

namespace MatchingService.Application.Interfaces;

public interface ITripEventPublisher
{
    Task PublishDriverRejectedAsync(DriverRejectedEvent message);
}
