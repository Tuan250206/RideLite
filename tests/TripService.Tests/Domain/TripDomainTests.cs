using FluentAssertions;
using Xunit;
using TripService.Domain;

namespace TripService.Tests.Domain;

public class TripDomainTests
{
    [Fact]
    public void Constructor_WhenValidArguments_ShouldInitializeTripWithRequestedStatus()
    {
        // Arrange & Act
        var trip = new Trip(
            Guid.NewGuid(),
            "123 Cach Mang Thang 8",
            "456 Le Van Sy",
            10.7769m, 106.7009m,
            10.7850m, 106.6821m,
            VehicleType.Bike,
            distance: 5.0m,
            estimatedTime: 15.0m,
            finalFare: 50000m
        );

        // Assert
        trip.TripId.Should().NotBeEmpty();
        trip.Status.Should().Be("Requested");
        trip.DriverId.Should().BeNull();
        trip.Rating.Should().BeNull();
    }

    [Fact]
    public void AcceptTrip_WhenInRequestedState_ShouldTransitionToAccepted()
    {
        // Arrange
        var trip = new Trip(
            Guid.NewGuid(), "A", "B", 10, 10, 11, 11,
            VehicleType.Bike, 2, 5, 20000
        );
        var driverId = "driver-123";

        // Act
        trip.AcceptTrip(driverId);

        // Assert
        trip.DriverId.Should().Be(driverId);
        trip.Status.Should().Be("Accepted");
    }

    [Fact]
    public void CompleteTrip_WhenInInvalidState_ShouldThrowInvalidOperationException()
    {
        // Arrange
        var trip = new Trip(
            Guid.NewGuid(), "A", "B", 10, 10, 11, 11,
            VehicleType.Bike, 2, 5, 20000
        );
        // Trip đang ở trạng thái "Requested", chưa thể Complete ngay

        // Act & Assert
        Action act = () => trip.CompleteTrip(5);

        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*trạng thái Requested*");
    }

    [Fact]
    public void FullTripLifecycle_ShouldTransitionStatesCorrectly()
    {
        // Arrange
        var trip = new Trip(
            Guid.NewGuid(), "A", "B", 10, 10, 11, 11,
            VehicleType.Bike, 3, 10, 30000
        );
        var driverId = "driver-999";

        // Act & Assert - Bước 1: Nhận chuyến
        trip.AcceptTrip(driverId);
        trip.Status.Should().Be("Accepted");

        // Act & Assert - Bước 2: Đón khách (Hệ thống trả về trạng thái "PickedUp")
        trip.PickupRider();
        trip.Status.Should().Be("PickedUp");

        // Act & Assert - Bước 3: Hoàn thành chuyến đi
        trip.CompleteTrip(5);
        trip.Status.Should().Be("Completed");
        trip.Rating.Should().Be(5);
    }
}