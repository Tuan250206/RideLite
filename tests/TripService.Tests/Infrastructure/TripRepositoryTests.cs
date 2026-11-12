using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;
using TripService.Domain;
using TripService.Infrastructure.Persistence;

namespace TripService.Tests.Infrastructure;

public class TripRepositoryTests : IDisposable
{
    private readonly TripDbContext _context;
    private readonly TripRepository _repository;

    public TripRepositoryTests()
    {
        // Sử dụng EF Core In-Memory cho môi trường test (mỗi test có database riêng)
        var options = new DbContextOptionsBuilder<TripDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        _context = new TripDbContext(options);
        _context.Database.EnsureCreated();

        _repository = new TripRepository(_context);
    }

    [Fact]
    public async Task AddAsync_ShouldSaveTripAndCreateOutboxMessage()
    {
        // Arrange
        var trip = new Trip(
            Guid.NewGuid(),
            "Quan 1", "Quan 3",
            10.7769m, 106.7009m,
            10.7850m, 106.6821m,
            VehicleType.Car4, 5, 15, 50000
        );

        // Act
        await _repository.AddAsync(trip);
        await _repository.SaveChangesAsync();

        // Assert 1: Kiểm tra Trip đã được lưu vào cơ sở dữ liệu
        var savedTrip = await _repository.GetByIdAsync(trip.TripId);
        savedTrip.Should().NotBeNull();
        savedTrip!.PickupAddress.Should().Be("Quan 1");

        // Assert 2: Kiểm tra Outbox Pattern hoạt động (tự sinh TripCreatedEvent trong outbox)
        var outboxMessage = await _context.TripOutboxes
            .FirstOrDefaultAsync(o => o.EventType == "TripCreatedEvent");
        
        outboxMessage.Should().NotBeNull();
        outboxMessage!.Payload.Should().Contain(trip.TripId.ToString());
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}