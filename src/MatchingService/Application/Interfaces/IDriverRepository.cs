using MatchingService.Domain;
using Matching.Domain;

namespace MatchingService.Application.Interfaces;

public interface IDriverRepository
{
    Task<Driver?> FindNearestDriverAsync(
        double latitude,
        double longitude,
        VehicleType vehicleType,
        double maxDistanceMeters = 5000);

    Task<Driver?> FindNearestDriverAsync(
        double latitude,
        double longitude,
        VehicleType vehicleType,
        IEnumerable<string> excludedDriverIds,
        double maxDistanceMeters = 5000);

    Task<List<Driver>> GetAvailableDriversAsync();
    Task<Driver?> GetDriverByIdAsync(string driverId);
    Task UpdateDriverAvailabilityAsync(string driverId, bool isAvailable);
    Task CreateDriverAsync(Driver driver);
    Task UpdateDriverLocationAsync(string driverId, double latitude, double longitude);
    Task<Driver?> FindByDriverIdAsync(string driverId);
    Task<List<Driver>> GetAllDriversAsync();
}
