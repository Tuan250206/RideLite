using System.Diagnostics.Metrics;

namespace PaymentService.Domain.Common;

public static class PaymentMetrics
{
    public const string MeterName = "SwiftRide.Payment";
    private static readonly Meter Meter = new(MeterName);

    // Bộ đếm giao dịch thành công và thất bại
    public static readonly Counter<long> PaymentSuccess = Meter.CreateCounter<long>("payment.success.count");
    public static readonly Counter<long> PaymentFailed = Meter.CreateCounter<long>("payment.failed.count");
}