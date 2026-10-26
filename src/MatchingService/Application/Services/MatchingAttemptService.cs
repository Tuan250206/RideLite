using System.Collections.Concurrent;
using MatchingService.Application.Interfaces;

namespace MatchingService.Application.Services;

public class MatchingAttemptService : IMatchingAttemptService
{
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<string, byte>>
        _attemptedDrivers = new();
    private readonly int _maxAttempts;

    public MatchingAttemptService(IConfiguration configuration)
    {
        _maxAttempts = configuration.GetValue<int?>("Matching:MaxAttempts") ?? 3;
        if (_maxAttempts < 1)
        {
            throw new InvalidOperationException(
                "Matching:MaxAttempts must be greater than zero.");
        }
    }

    public bool TryAddAttempt(Guid tripId, string driverId)
    {
        var drivers = _attemptedDrivers.GetOrAdd(
            tripId,
            _ => new ConcurrentDictionary<string, byte>(
                StringComparer.OrdinalIgnoreCase));

        return drivers.TryAdd(driverId, 0);
    }

    public void RemoveTrip(Guid tripId)
    {
        _attemptedDrivers.TryRemove(tripId, out _);
    }

    public List<string> GetAttemptedDrivers(Guid tripId)
    {
        if (!_attemptedDrivers.TryGetValue(tripId, out var drivers))
        {
            return new List<string>();
        }

        return drivers.Keys.ToList();
    }

    public int MaxAttempts => _maxAttempts;
}