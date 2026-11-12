using System.Diagnostics.Metrics;

namespace NotificationService.Services;

public static class NotificationTelemetry
{
    public const string MeterName = "SwiftRide.Notification";

    private static readonly Meter Meter = new(MeterName);

    public static readonly Counter<long> NotificationsCreated =
        Meter.CreateCounter<long>("notifications.created");

    public static readonly Counter<long> NotificationsDelivered =
        Meter.CreateCounter<long>("notifications.delivered");

    public static readonly Counter<long> NotificationsDuplicate =
        Meter.CreateCounter<long>("notifications.duplicate");

    public static readonly Counter<long> NotificationsFailed =
        Meter.CreateCounter<long>("notifications.failed");

    public static readonly Histogram<double> NotificationDeliveryDuration =
        Meter.CreateHistogram<double>("notifications.delivery.duration", "s");
}
