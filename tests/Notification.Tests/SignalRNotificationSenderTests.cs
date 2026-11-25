using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NotificationService.Hubs;
using NotificationService.Models;
using NotificationService.Services;

namespace Notification.Tests;

public sealed class SignalRNotificationSenderTests
{
    [Fact]
    public async Task DuplicateNotification_IsNotPushedAgain()
    {
        var (sender, proxy) = Create(saveResult: false);

        await sender.SendToUserAsync("rider-1", "t", "m", Guid.NewGuid());

        proxy.Verify(x => x.SendCoreAsync(
            It.IsAny<string>(), It.IsAny<object?[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task NewNotification_IsPushedOnce()
    {
        var (sender, proxy) = Create(saveResult: true);

        await sender.SendToUserAsync("rider-1", "t", "m", Guid.NewGuid());

        proxy.Verify(x => x.SendCoreAsync(
            "ReceiveNotification", It.IsAny<object?[]>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PersistenceFailure_PropagatesSoBrokerCanRetry()
    {
        var store = new Mock<INotificationStore>();
        store.Setup(x => x.SaveAsync(It.IsAny<NotificationRecord>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("mongo down"));
        var (sender, proxy) = Create(store.Object);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => sender.SendToUserAsync("rider-1", "t", "m", Guid.NewGuid()));

        proxy.Verify(x => x.SendCoreAsync(
            It.IsAny<string>(), It.IsAny<object?[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void NotificationIds_AreStableForSameBusinessKey()
    {
        var trip = Guid.NewGuid();

        Assert.Equal(NotificationIds.From("trip-completed", trip), NotificationIds.From("trip-completed", trip));
        Assert.NotEqual(NotificationIds.From("trip-completed", trip), NotificationIds.From("payment-failed", trip));
    }

    private static (SignalRNotificationSender, Mock<IClientProxy>) Create(bool saveResult)
    {
        var store = new Mock<INotificationStore>();
        store.Setup(x => x.SaveAsync(It.IsAny<NotificationRecord>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(saveResult);
        return Create(store.Object);
    }

    private static (SignalRNotificationSender, Mock<IClientProxy>) Create(INotificationStore store)
    {
        var proxy = new Mock<IClientProxy>();
        var clients = new Mock<IHubClients>();
        clients.Setup(x => x.Group("rider-1")).Returns(proxy.Object);
        var hub = new Mock<IHubContext<NotificationHub>>();
        hub.SetupGet(x => x.Clients).Returns(clients.Object);

        return (new SignalRNotificationSender(
            hub.Object, store, NullLogger<SignalRNotificationSender>.Instance), proxy);
    }
}
