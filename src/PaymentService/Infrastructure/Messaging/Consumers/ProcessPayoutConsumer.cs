using MassTransit;
using Microsoft.Extensions.Logging;
using PaymentService.Application.Events;
using PaymentService.Application.Factories;
using PaymentService.Domain.Enums;

namespace PaymentService.Infrastructure.Messaging.Consumers;

public class ProcessPayoutConsumer : IConsumer<ProcessPayoutCommand>
{
    private readonly IPaymentMethodProcessorFactory _processorFactory;
    private readonly ILogger<ProcessPayoutConsumer> _logger;

    public ProcessPayoutConsumer(
        IPaymentMethodProcessorFactory processorFactory,
        ILogger<ProcessPayoutConsumer> logger)
    {
        _processorFactory = processorFactory;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<ProcessPayoutCommand> context)
    {
        var msg = context.Message;
        _logger.LogInformation("Bắt đầu xử lý Payout cho TripId: {TripId}, PaymentId: {PaymentId}", msg.TripId, msg.PaymentId);

        try
        {
            var method = Enum.TryParse<PaymentMethod>(msg.Method, true, out var m) ? m : PaymentMethod.WALLET;
            var processor = _processorFactory.Create(method);

            var payout = await processor.PayoutAsync(msg.PaymentId);

            if (payout.Status == "SUCCESS")
            {
                _logger.LogInformation("Payout thành công cho TripId: {TripId}", msg.TripId);
                await context.Publish(new PayoutCompletedEvent
                {
                    TripId = msg.TripId,
                    PaymentId = msg.PaymentId
                });
            }
            else
            {
                _logger.LogWarning("Payout thất bại cho TripId: {TripId}: {Message}", msg.TripId, payout.Message);
                await context.Publish(new PayoutFailedEvent
                {
                    TripId = msg.TripId,
                    PaymentId = msg.PaymentId,
                    Reason = payout.Message
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi ngoại lệ khi Payout TripId: {TripId}", msg.TripId);
            await context.Publish(new PayoutFailedEvent
            {
                TripId = msg.TripId,
                PaymentId = msg.PaymentId,
                Reason = ex.Message
            });
        }
    }
}