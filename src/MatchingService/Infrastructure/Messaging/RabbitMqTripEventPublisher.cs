using MassTransit;
using MatchingService.Application.Interfaces;
using SwiftRide.Events;

namespace MatchingService.Infrastructure.Messaging;

public class RabbitMqTripEventPublisher : ITripEventPublisher
{
    private readonly IPublishEndpoint _publishEndpoint;

    public RabbitMqTripEventPublisher(IPublishEndpoint publishEndpoint)
    {
        _publishEndpoint = publishEndpoint;
    }

    public Task PublishDriverRejectedAsync(DriverRejectedEvent message)
        => _publishEndpoint.Publish(message);
}