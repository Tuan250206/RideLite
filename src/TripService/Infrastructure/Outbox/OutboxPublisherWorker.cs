using System.Text.Json;
using System.Text.Json.Serialization;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SwiftRide.Events;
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
                var dbContext = scope.ServiceProvider.GetRequiredService<TripDbContext>();
                var publishEndpoint = scope.ServiceProvider.GetRequiredService<IPublishEndpoint>();

                var pendingEvents = await dbContext.TripOutboxes
                    .Where(o => o.ProcessedAt == null && o.RetryCount < 3)
                    .OrderBy(o => o.CreatedAt)
                    .Take(10)
                    .ToListAsync(stoppingToken);

                foreach (var outbox in pendingEvents)
                {
                    try 
                    {
                        if (outbox.EventType == "TripCreatedEvent")
                        {
                            var options = new JsonSerializerOptions
                            {
                                PropertyNameCaseInsensitive = true,
                                Converters = { new JsonStringEnumConverter() } // Bắt buộc có để đọc Enum VehicleType
                            };

                            var tripEvent = JsonSerializer.Deserialize<TripCreatedEvent>(outbox.Payload, options);

                            if (tripEvent != null && tripEvent.TripId != Guid.Empty)
                            {
                                await publishEndpoint.Publish(tripEvent, stoppingToken);
                                _logger.LogInformation("==> [OUTBOX PUBLISHED] TripId: {TripId} | Lat: {Lat}, Lng: {Lng}",
                                    tripEvent.TripId, tripEvent.PickupLat, tripEvent.PickupLng);
                            }
                            else
                            {
                                _logger.LogError("==> [OUTBOX ERROR] Deserialize ra TripId rỗng! Payload gốc: {Payload}", outbox.Payload);
                            }
                        }
                        else if (outbox.EventType == "TripCompletedEvent")
                        {
                            var completedOptions = new JsonSerializerOptions
                            {
                                PropertyNameCaseInsensitive = true
                            };

                            var completedEvent = JsonSerializer.Deserialize<TripCompletedEvent>(
                                outbox.Payload, completedOptions);

                            if (completedEvent != null && completedEvent.TripId != Guid.Empty)
                            {
                                await publishEndpoint.Publish(completedEvent, stoppingToken);
                                _logger.LogInformation(
                                    "==> [OUTBOX PUBLISHED] TripCompletedEvent TripId: {TripId} | Fare: {Fare}",
                                    completedEvent.TripId, completedEvent.FinalFare);
                            }
                            else
                            {
                                _logger.LogError(
                                    "==> [OUTBOX ERROR] TripCompletedEvent deserialize loi: {Payload}",
                                    outbox.Payload);
                            }
                        }
                        else
                        {
                            _logger.LogWarning(
                                "==> [OUTBOX SKIP] Chua ho tro EventType: {EventType}", outbox.EventType);
                        }

                        outbox.MarkAsProcessed();
                        _logger.LogInformation("Đã publish Outbox Event {EventType} - {Id}", outbox.EventType, outbox.Id);
                    }
                    catch (Exception ex)
                    {
                        outbox.RecordFailure(ex.Message);
                        _logger.LogError(ex, "Lỗi khi gửi Outbox Event {Id}", outbox.Id);
                    }
                }

                if (pendingEvents.Count > 0)
                {
                    await dbContext.SaveChangesAsync(stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi trong Outbox Worker Process");
            }

            await Task.Delay(1000, stoppingToken);
        }
    }
}