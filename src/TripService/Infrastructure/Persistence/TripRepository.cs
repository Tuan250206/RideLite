using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TripService.Application.Interfaces;
using TripService.Domain;

namespace TripService.Infrastructure.Persistence;

public class TripRepository : ITripRepository
{
    private readonly TripDbContext _context;

    public TripRepository(TripDbContext context)
    {
        _context = context;
    }

    public async Task<Trip?> GetByIdAsync(Guid tripId)
    {
        return await _context.Trips.FirstOrDefaultAsync(t => t.TripId == tripId);
    }

    public async Task AddAsync(Trip trip)
    {
        // 1. Thêm bản ghi chuyến đi vào DbContext
        await _context.Trips.AddAsync(trip);

        // 2. Đóng gói dữ liệu sự kiện TripCreatedEvent
        var tripCreatedEvent = new
        {
            TripId = trip.TripId,
            PassengerId = trip.RiderId,
            VehicleType = (int)trip.VehicleType, // Mapped int
            PickupAddress = trip.PickupAddress,
            DropoffAddress = trip.DropoffAddress,
            PickupLat = trip.PickupLat,
            PickupLng = trip.PickupLng,
            DropoffLat = trip.DropoffLat,
            DropoffLng = trip.DropoffLng,
            CreatedAt = DateTime.UtcNow
        };

        var payloadJson = JsonSerializer.Serialize(tripCreatedEvent);

        // 3. Khởi tạo Outbox message bằng Constructor chuẩn
        var outboxMessage = new TripOutbox("TripCreatedEvent", payloadJson);

        // 4. Thêm sự kiện vào DbContext để lưu cùng 1 Transaction
        await _context.TripOutboxes.AddAsync(outboxMessage);
    }

    public async Task UpdateAsync(Trip trip)
    {
        _context.Trips.Update(trip);
        await Task.CompletedTask;
    }

    public async Task SaveChangesAsync()
    {
        await _context.SaveChangesAsync();
    }
}