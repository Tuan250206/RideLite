using Microsoft.Extensions.Diagnostics.HealthChecks;
using NotificationService.Services;

namespace NotificationService.HealthChecks;

public sealed class MongoDbHealthCheck(NotificationStore notificationStore) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await notificationStore.PingAsync(cancellationToken);
            return HealthCheckResult.Healthy("MongoDB is reachable.");
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy("MongoDB ping failed.", exception);
        }
    }
}
