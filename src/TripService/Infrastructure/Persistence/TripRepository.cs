using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using SwiftRide.Events;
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
        await _context.Trips.AddAsync(trip);

        var tripCreatedEvent = new TripCreatedEvent
        {
            TripId = trip.TripId,
            RiderId = trip.RiderId,
            VehicleType = trip.VehicleType,
            PickupAddress = trip.PickupAddress,
            DropoffAddress = trip.DropoffAddress,
            PickupLat = trip.PickupLat,
            PickupLng = trip.PickupLng,
            DropoffLat = trip.DropoffLat,
            DropoffLng = trip.DropoffLng,
            CreatedAt = trip.CreatedAt
        };

        // Serialize theo chuẩn camelCase để MassTransit đọc chuẩn 100%
        var options = new JsonSerializerOptions 
        { 
            // PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            // PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() }
        };
        var payloadJson = JsonSerializer.Serialize(tripCreatedEvent, options);

        var outboxMessage = new TripOutbox("TripCreatedEvent", payloadJson);
        await _context.TripOutboxes.AddAsync(outboxMessage);
    }

    public async Task UpdateAsync(Trip trip)
    {
        if (trip.Status == "Completed")
        {
            var tripId = trip.TripId.ToString();
            var alreadyQueued = await _context.TripOutboxes
                .AnyAsync(o => o.EventType == "TripCompletedEvent" && o.Payload.Contains(tripId));

            if (!alreadyQueued)
            {
                var completedEvent = new TripCompletedEvent
                {
                    TripId = trip.TripId,
                    RiderId = trip.RiderId,
                    DriverId = trip.DriverId ?? string.Empty,
                    FinalFare = trip.FinalFare,
                    PaymentMethod = trip.PaymentMethod,
                    PaymentToken = trip.PaymentToken,
                    CompletedAt = trip.CompletedAt ?? DateTime.UtcNow
                };

                var options = new JsonSerializerOptions
                {
                    Converters = { new JsonStringEnumConverter() }
                };

                await _context.TripOutboxes.AddAsync(
                    new TripOutbox(
                        "TripCompletedEvent",
                        JsonSerializer.Serialize(completedEvent, options)));
            }
        }

        _context.Trips.Update(trip);
    }

    public async Task SaveChangesAsync()
    {
        await _context.SaveChangesAsync();
    }
    
    public async Task<IEnumerable<Trip>> GetByStatusAsync(string status)
    {
        return await _context.Trips
            .Where(t => t.Status == status)
            .ToListAsync();
    }

    public async Task<IEnumerable<Trip>> GetActiveByDriverIdAsync(string driverId)
    {
        return await _context.Trips
            .Where(t => t.DriverId == driverId &&
                        (t.Status == "Requested" ||
                         t.Status == "Accepted" ||
                         t.Status == "PickedUp"))
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync();
    }
}