using System.Text.Json;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PaymentService.Application.Events;
using PaymentService.Domain.Entities;
using PaymentService.Domain.Interfaces;

namespace PaymentService.Infrastructure.Messaging;

// Quét outbox nhúng trong document Payments, publish những event chưa gửi.
public class PaymentOutboxWorker : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(3);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PaymentOutboxWorker> _logger;

    public PaymentOutboxWorker(IServiceScopeFactory scopeFactory, ILogger<PaymentOutboxWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await DispatchAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Quét outbox thất bại, thử lại vòng sau.");
            }

            try { await Task.Delay(Interval, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task DispatchAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IPaymentRepository>();
        // IPublishEndpoint là scoped -> phải resolve trong scope, không inject vào singleton.
        var publisher = scope.ServiceProvider.GetRequiredService<IPublishEndpoint>();

        foreach (var payment in await repository.GetWithPendingEventsAsync(ct))
        {
            foreach (var evt in payment.PendingEvents ?? new List<PendingPaymentEvent>())
            {
                try
                {
                    await PublishAsync(publisher, evt, ct);
                    await repository.RemovePendingEventAsync(payment.PaymentId, evt.EventId, ct);

                    _logger.LogInformation(
                        "Đã publish {EventType} cho payment {PaymentId}.",
                        evt.EventType, payment.PaymentId);
                }
                catch (Exception ex)
                {
                    // Không xoá -> vòng sau thử lại. Đây là at-least-once.
                    _logger.LogWarning(ex,
                        "Publish {EventType} cho payment {PaymentId} thất bại, giữ lại outbox.",
                        evt.EventType, payment.PaymentId);
                }
            }
        }
    }

    private static Task PublishAsync(IPublishEndpoint publisher, PendingPaymentEvent evt, CancellationToken ct)
        => evt.EventType switch
        {
            nameof(PaymentCompletedEvent) => publisher.Publish(
                JsonSerializer.Deserialize<PaymentCompletedEvent>(evt.Payload, PaymentEventFactory.JsonOptions)!, ct),
            nameof(PaymentFailedEvent) => publisher.Publish(
                JsonSerializer.Deserialize<PaymentFailedEvent>(evt.Payload, PaymentEventFactory.JsonOptions)!, ct),
            nameof(PaymentRefundedEvent) => publisher.Publish(
                JsonSerializer.Deserialize<PaymentRefundedEvent>(evt.Payload, PaymentEventFactory.JsonOptions)!, ct),
            _ => throw new InvalidOperationException($"Loại event không hỗ trợ: {evt.EventType}")
        };
}