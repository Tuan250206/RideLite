using System.Text;
using System.Text.Json;
using MatchingService.Application.Interfaces;
using RabbitMQ.Client;
using SwiftRide.Events;

namespace MatchingService.Infrastructure.Messaging;

public class RabbitMqTripEventPublisher : ITripEventPublisher
{
    private readonly ConnectionFactory _connectionFactory = new()
    {
        HostName = "localhost",
        UserName = "guest",
        Password = "guest"
    };

    public Task PublishDriverRejectedAsync(DriverRejectedEvent message)
    {
        using var connection = _connectionFactory.CreateConnection();
        using var channel = connection.CreateModel();

        channel.ExchangeDeclare(
            exchange: "trip_events",
            type: ExchangeType.Topic,
            durable: true);

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));
        channel.BasicPublish(
            exchange: "trip_events",
            routingKey: "driverrejectedevent",
            basicProperties: null,
            body: body);

        return Task.CompletedTask;
    }
}
