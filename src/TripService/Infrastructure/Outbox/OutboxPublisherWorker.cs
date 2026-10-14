using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using TripService.Infrastructure.Persistence;

namespace TripService.Infrastructure.Outbox;

public class OutboxPublisherWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<OutboxPublisherWorker> _logger;

    public OutboxPublisherWorker(
        IServiceProvider serviceProvider,
        ILogger<OutboxPublisherWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var dbContext = scope.ServiceProvider
                    .GetRequiredService<TripDbContext>();

                var pendingEvents = await dbContext.TripOutboxes
                    .Where(o => o.ProcessedAt == null && o.RetryCount < 3)
                    .OrderBy(o => o.CreatedAt)
                    .Take(10)
                    .ToListAsync(stoppingToken);

                if (pendingEvents.Count > 0)
                {
                    var factory = new ConnectionFactory
                    {
                        HostName = "localhost",
                        UserName = "guest",
                        Password = "guest"
                    };

                    using var connection = factory.CreateConnection();
                    using var channel = connection.CreateModel();

                    channel.ExchangeDeclare(
                        exchange: "trip_events",
                        type: ExchangeType.Topic,
                        durable: true);

                    foreach (var outbox in pendingEvents)
                    {
                        try
                        {
                            var body = Encoding.UTF8.GetBytes(outbox.Payload);
                            var routingKey = outbox.EventType.ToLowerInvariant();

                            channel.BasicPublish(
                                exchange: "trip_events",
                                routingKey: routingKey,
                                basicProperties: null,
                                body: body);

                            outbox.MarkAsProcessed();

                            _logger.LogInformation(
                                "Đã publish Outbox Event {EventType} - {Id}",
                                outbox.EventType,
                                outbox.Id);
                        }
                        catch (Exception ex)
                        {
                            outbox.RecordFailure(ex.Message);

                            _logger.LogError(
                                ex,
                                "Lỗi khi gửi Outbox Event {Id}",
                                outbox.Id);
                        }
                    }

                    await dbContext.SaveChangesAsync(stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi trong Outbox Worker Process");
            }

            await Task.Delay(500, stoppingToken);
        }
    }
}