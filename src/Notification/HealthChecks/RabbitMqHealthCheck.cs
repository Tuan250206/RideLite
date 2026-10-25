using System.Net.Sockets;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace NotificationService.HealthChecks;

public sealed class RabbitMqHealthCheck(IConfiguration configuration) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var host = configuration["RabbitMQ:Host"] ?? "localhost";
        var port = configuration.GetValue("RabbitMQ:Port", 5672);

        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(host, port, cancellationToken);
            return HealthCheckResult.Healthy("RabbitMQ is accepting connections.");
        }
        catch (SocketException exception)
        {
            return HealthCheckResult.Unhealthy("RabbitMQ is unreachable.", exception);
        }
    }
}
