using System.Security.Cryptography;
using System.Text;

namespace NotificationService.Services;

// Stable ID from a business key so a re-published event maps to the same notification.
public static class NotificationIds
{
    public static Guid From(string kind, Guid tripId, string? discriminator = null)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{kind}:{tripId:N}:{discriminator}"));
        return new Guid(bytes.AsSpan(0, 16));
    }
}
