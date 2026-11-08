using TripService.Domain;
using SwiftRide.Events;

namespace TripService.Application.Interfaces;
//Tạo interface cho Repository để tuân thủ nguyên tắc Dependency Inversion (DIP) và Interface Segregation (ISP)
public interface ITripRepository
{
    Task<Trip?> GetByIdAsync(Guid tripId);
    Task AddAsync(Trip trip);
    Task UpdateAsync(Trip trip);
    Task SaveChangesAsync();
    Task<IEnumerable<Trip>> GetByStatusAsync(string status);
    Task<IEnumerable<Trip>> GetActiveByDriverIdAsync(string driverId);
}