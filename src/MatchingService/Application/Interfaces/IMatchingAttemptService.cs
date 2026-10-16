namespace MatchingService.Application.Interfaces;

public interface IMatchingAttemptService
{
    int MaxAttempts { get; }
    bool TryAddAttempt(Guid tripId, string driverId);
    void RemoveTrip(Guid tripId);
    List<string> GetAttemptedDrivers(Guid tripId);
}
