using System.Text;
using System.Text.Json;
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

    public OutboxPublisherWorker(IServiceProvider serviceProvider, ILogger<OutboxPublisherWorker> logger)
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
                var dbContext = scope.ServiceProvider.GetRequiredService<TripDbContext>();

                // Lấy các Outbox event chưa xử lý (ProcessedAt == null)
                var pendingEvents = await dbContext.TripOutboxes
                    .Where(o => o.ProcessedAt == null && o.RetryCount < 3)
                    .OrderBy(o => o.CreatedAt)
                    .Take(10)
                    .ToListAsync(stoppingToken);

                if (pendingEvents.Any())
                {
                    // Kết nối RabbitMQ và bắn sự kiện sang Exchange
                    var factory = new ConnectionFactory() { HostName = "localhost" };
                    using var connection = await factory.CreateConnectionAsync(stoppingToken);
                    using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

                    await channel.ExchangeDeclareAsync(exchange: "trip_events", type: ExchangeType.Topic, durable: true, cancellationToken: stoppingToken);

                    foreach (var outbox in pendingEvents)
                    {
                        try
                        {
                            var body = Encoding.UTF8.GetBytes(outbox.Payload);
                            var routingKey = outbox.EventType.ToLower();

                            await channel.BasicPublishAsync(
                                exchange: "trip_events",
                                routingKey: routingKey,
                                mandatory: false,
                                body: body,
                                cancellationToken: stoppingToken);

                            outbox.MarkAsProcessed();
                            _logger.LogInformation("Đã publish thành công Outbox Event: {EventType} - {Id}", outbox.EventType, outbox.Id);
                        }
                        catch (Exception ex)
                        {
                            outbox.RecordFailure(ex.Message);
                            _logger.LogError(ex, "Lỗi khi bắn event Outbox: {Id}", outbox.Id);
                        }
                    }

                    await dbContext.SaveChangesAsync(stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi trong Outbox Worker Process");
            }

            // Chờ 5 giây quét DB 1 lần
            await Task.Delay(5000, stoppingToken);
        }
    }
}