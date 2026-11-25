using MassTransit;
using Moq;
using NotificationService.Consumers;
using NotificationService.Services;
using PaymentService.Application.Events;
using SwiftRide.Events;

namespace Notification.Tests;

public sealed class PaymentEventConsumersTests
{
    [Fact]
    public async Task CompletedPayment_UsesStableBusinessIdAndRider()
    {
        var sender = new Mock<INotificationSender>();
        var message = new PaymentCompletedEvent
        {
            TripId = Guid.NewGuid(),
            PaymentId = Guid.NewGuid(),
            RiderId = Guid.NewGuid(),
            Amount = 50000
        };
        var context = new Mock<ConsumeContext<PaymentCompletedEvent>>();
        context.SetupGet(x => x.Message).Returns(message);

        await new PaymentEventConsumer(sender.Object).Consume(context.Object);

        sender.Verify(x => x.SendToUserAsync(
            message.RiderId.ToString(), "Thanh toán thành công", It.IsAny<string>(),
            NotificationIds.From("payment-completed", message.TripId, message.PaymentId.ToString()),
            It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RefundedPayment_NotifiesRider()
    {
        var sender = new Mock<INotificationSender>();
        var message = new PaymentRefundedEvent
        {
            TripId = Guid.NewGuid(),
            PaymentId = Guid.NewGuid(),
            RiderId = Guid.NewGuid()
        };
        var context = new Mock<ConsumeContext<PaymentRefundedEvent>>();
        context.SetupGet(x => x.Message).Returns(message);

        await new PaymentRefundedEventConsumer(sender.Object).Consume(context.Object);

        sender.Verify(x => x.SendToUserAsync(
            message.RiderId.ToString(), "Đã hoàn tiền", It.IsAny<string>(),
            NotificationIds.From("payment-refunded", message.TripId, message.PaymentId.ToString()),
            It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(true, "Thanh toán thành công")]
    [InlineData(false, "Thanh toán thất bại")]
    public async Task SettledPayment_PreservesBothOutcomes(bool success, string title)
    {
        var sender = new Mock<INotificationSender>();
        var message = new PaymentSettledEvent { RiderId = "rider-1", IsSuccess = success };
        var context = new Mock<ConsumeContext<PaymentSettledEvent>>();
        context.SetupGet(x => x.Message).Returns(message);

        await new PaymentSettledEventConsumer(sender.Object).Consume(context.Object);

        sender.Verify(x => x.SendToUserAsync(
            message.RiderId, title, It.IsAny<string>(), It.IsAny<Guid?>(),
            It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
