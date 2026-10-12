namespace MatchingService.Services;

public class MatchingAttemptService
{
    // Lưu danh sách driver đã được thử cho từng Trip
    private readonly Dictionary<Guid, HashSet<string>> _attemptedDrivers = new();

    // Số lần thử tối đa
    private const int MaxAttempts = 3;

    public bool HasAttempted(Guid tripId, string driverId)
    {
        if (!_attemptedDrivers.TryGetValue(tripId, out var drivers))
        {
            return false;
        }

        return drivers.Contains(driverId);
    }

    public void AddAttempt(Guid tripId, string driverId)
    {
        if (!_attemptedDrivers.TryGetValue(tripId, out var drivers))
        {
            drivers = new HashSet<string>();
            _attemptedDrivers[tripId] = drivers;
        }

        drivers.Add(driverId);
    }

    public int GetAttemptCount(Guid tripId)
    {
        if (!_attemptedDrivers.TryGetValue(tripId, out var drivers))
        {
            return 0;
        }

        return drivers.Count;
    }

    public bool CanTryAgain(Guid tripId)
    {
        return GetAttemptCount(tripId) < MaxAttempts;
    }

    public void RemoveTrip(Guid tripId)
    {
        _attemptedDrivers.Remove(tripId);
    }

    public List<string> GetAttemptedDrivers(Guid tripId)
    {
        if (!_attemptedDrivers.TryGetValue(tripId, out var drivers))
        {
            return new List<string>();
        }

        return drivers.ToList();
    }
}