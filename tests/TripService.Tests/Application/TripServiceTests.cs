using FluentAssertions;
using Moq;
using Xunit;
using TripService.Application.Services;
using TripService.Application.DTOs;
using TripService.Application.Interfaces;
using TripService.Domain;

namespace TripService.Tests.Application;

public class TripServiceTests
{
    private readonly Mock<ITripRepository> _tripRepositoryMock;
    private readonly TripService.Application.Services.TripService _tripService;

    public TripServiceTests()
    {
        // 1. Khởi tạo Mock cho Repository để cách ly hoàn toàn Database thực
        _tripRepositoryMock = new Mock<ITripRepository>();

        // 2. Khởi tạo TripService và truyền Mock repository vào
        _tripService = new TripService.Application.Services.TripService(_tripRepositoryMock.Object);
    }

    [Fact]
    public async Task CreateTripAsync_WhenValidRequest_ShouldReturnTripResponseDto()
    {
        // Arrange (Chuẩn bị dữ liệu đầu vào)
        var request = new CreateTripRequest
        {
            RiderId = Guid.NewGuid(),
            PickupAddress = "123 Cach Mang Thang 8, Q3",
            DropoffAddress = "456 Le Van Sy, QPN",
            PickupLat = 10.7769m,
            PickupLng = 106.7009m,
            DropoffLat = 10.7850m,
            DropoffLng = 106.6821m,
            VehicleType = VehicleType.Car4
        };

        // Giả lập hành vi Repository khi gọi AddAsync và SaveChangesAsync
        _tripRepositoryMock.Setup(repo => repo.AddAsync(It.IsAny<Trip>()))
                           .Returns(Task.CompletedTask);
        _tripRepositoryMock.Setup(repo => repo.SaveChangesAsync())
                           .Returns(Task.CompletedTask);

        // Act (Thực thi phương thức cần test)
        var result = await _tripService.CreateTripAsync(request);

        // Assert (Kiểm tra kết quả bằng FluentAssertions)
        result.Should().NotBeNull();
        result.RiderId.Should().Be(request.RiderId);
        result.PickupAddress.Should().Be(request.PickupAddress);
        result.DropoffAddress.Should().Be(request.DropoffAddress);

        // Xác thực các phương thức của Repository đã được gọi đúng chuẩn
        _tripRepositoryMock.Verify(repo => repo.AddAsync(It.IsAny<Trip>()), Times.Once);
        _tripRepositoryMock.Verify(repo => repo.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task GetTripByIdAsync_WhenTripExists_ShouldReturnTripResponseDto()
    {
        // Arrange
        var tripId = Guid.NewGuid();
        var dummyTrip = new Trip(
            Guid.NewGuid(),
            "A", "B", 10, 10, 11, 11,
            VehicleType.Bike, 5, 15, 50000
        );

        _tripRepositoryMock.Setup(repo => repo.GetByIdAsync(tripId))
                           .ReturnsAsync(dummyTrip);

        // Act
        var result = await _tripService.GetTripByIdAsync(tripId);

        // Assert
        result.Should().NotBeNull();
        _tripRepositoryMock.Verify(repo => repo.GetByIdAsync(tripId), Times.Once);
    }

    [Fact]
    public async Task GetTripByIdAsync_WhenTripDoesNotExist_ShouldReturnNull()
    {
        // Arrange
        var tripId = Guid.NewGuid();
        _tripRepositoryMock.Setup(repo => repo.GetByIdAsync(tripId))
                           .ReturnsAsync((Trip?)null);

        // Act
        var result = await _tripService.GetTripByIdAsync(tripId);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public async Task AcceptTripAsync_WhenTripExists_ShouldUpdateTripStatusToAccepted()
    {
        // Arrange
        var tripId = Guid.NewGuid();
        var driverId = "driver-456";
        
        // Tạo một Trip giả lập ở trạng thái ban đầu (Requested)
        var dummyTrip = new Trip(
            Guid.NewGuid(),
            "Quan 1", "Quan 3", 10.7769m, 106.7009m, 10.7850m, 106.6821m,
            VehicleType.Car4, 5, 15, 50000
        );

        // Giả lập repository trả về chuyến đi khi tìm kiếm theo ID
        _tripRepositoryMock.Setup(repo => repo.GetByIdAsync(tripId))
                           .ReturnsAsync(dummyTrip);
        _tripRepositoryMock.Setup(repo => repo.UpdateAsync(It.IsAny<Trip>()))
                           .Returns(Task.CompletedTask);
        _tripRepositoryMock.Setup(repo => repo.SaveChangesAsync())
                           .Returns(Task.CompletedTask);

        // Act
        await _tripService.AcceptTripAsync(tripId, driverId);

        // Assert
        dummyTrip.DriverId.Should().Be(driverId);
        
        // Xác thực repository đã gọi các hàm cập nhật và lưu thay đổi
        _tripRepositoryMock.Verify(repo => repo.GetByIdAsync(tripId), Times.Once);
        _tripRepositoryMock.Verify(repo => repo.UpdateAsync(dummyTrip), Times.Once);
        _tripRepositoryMock.Verify(repo => repo.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task AcceptTripAsync_WhenTripDoesNotExist_ShouldThrowKeyNotFoundException()
    {
        // Arrange
        var tripId = Guid.NewGuid();
        var driverId = "driver-456";

        // Giả lập không tìm thấy chuyến đi (trả về null)
        _tripRepositoryMock.Setup(repo => repo.GetByIdAsync(tripId))
                           .ReturnsAsync((Trip?)null);

        // Act & Assert
        // Kiểm tra xem hàm có quăng đúng ngoại lệ KeyNotFoundException hay không
        Func<Task> act = async () => await _tripService.AcceptTripAsync(tripId, driverId);

        await act.Should().ThrowAsync<KeyNotFoundException>()
                 .WithMessage("Không tìm thấy chuyến đi.");

        // Đảm bảo không gọi update nếu không tìm thấy chuyến
        _tripRepositoryMock.Verify(repo => repo.UpdateAsync(It.IsAny<Trip>()), Times.Never);
    }

   [Fact]
    public async Task CompleteTripAsync_WhenTripExists_ShouldCompleteTripSuccessfully()
    {
        // Arrange
        var tripId = Guid.NewGuid();
        var driverId = "driver-456";
        int? rating = 5;
        
        var dummyTrip = new Trip(
            Guid.NewGuid(),
            "Quan 1", "Quan 3", 10.7769m, 106.7009m, 10.7850m, 106.6821m,
            VehicleType.Car4, 5, 15, 50000
        );

        // Đưa chuyến đi đi qua các trạng thái hợp lệ: Nhận chuyến -> Đón khách -> Hoàn thành
        dummyTrip.AcceptTrip(driverId);
        dummyTrip.PickupRider(); // Chuyển sang trạng thái đang di chuyển để có thể hoàn thành

        _tripRepositoryMock.Setup(repo => repo.GetByIdAsync(tripId))
                           .ReturnsAsync(dummyTrip);
        _tripRepositoryMock.Setup(repo => repo.UpdateAsync(It.IsAny<Trip>()))
                           .Returns(Task.CompletedTask);
        _tripRepositoryMock.Setup(repo => repo.SaveChangesAsync())
                           .Returns(Task.CompletedTask);

        // Act
        await _tripService.CompleteTripAsync(tripId, rating);

        // Assert
        _tripRepositoryMock.Verify(repo => repo.GetByIdAsync(tripId), Times.Once);
        _tripRepositoryMock.Verify(repo => repo.UpdateAsync(dummyTrip), Times.Once);
        _tripRepositoryMock.Verify(repo => repo.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task CompleteTripAsync_WhenTripDoesNotExist_ShouldThrowKeyNotFoundException()
    {
        // Arrange
        var tripId = Guid.NewGuid();

        _tripRepositoryMock.Setup(repo => repo.GetByIdAsync(tripId))
                           .ReturnsAsync((Trip?)null);

        // Act & Assert
        Func<Task> act = async () => await _tripService.CompleteTripAsync(tripId, 5);

        await act.Should().ThrowAsync<KeyNotFoundException>()
                 .WithMessage("Không tìm thấy chuyến đi.");

        _tripRepositoryMock.Verify(repo => repo.UpdateAsync(It.IsAny<Trip>()), Times.Never);
    }

    [Fact]
    public async Task PickupTripAsync_WhenDriverMatches_ShouldPickupSuccessfully()
    {
        // Arrange
        var tripId = Guid.NewGuid();
        var driverId = "driver-456";
        
        var dummyTrip = new Trip(
            Guid.NewGuid(),
            "Quan 1", "Quan 3", 10.7769m, 106.7009m, 10.7850m, 106.6821m,
            VehicleType.Car4, 5, 15, 50000
        );
        dummyTrip.AcceptTrip(driverId);

        _tripRepositoryMock.Setup(repo => repo.GetByIdAsync(tripId))
                           .ReturnsAsync(dummyTrip);
        _tripRepositoryMock.Setup(repo => repo.UpdateAsync(It.IsAny<Trip>()))
                           .Returns(Task.CompletedTask);
        _tripRepositoryMock.Setup(repo => repo.SaveChangesAsync())
                           .Returns(Task.CompletedTask);

        // Act
        await _tripService.PickupTripAsync(tripId, driverId);

        // Assert
        _tripRepositoryMock.Verify(repo => repo.UpdateAsync(dummyTrip), Times.Once);
        _tripRepositoryMock.Verify(repo => repo.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task PickupTripAsync_WhenDriverDoesNotMatch_ShouldThrowUnauthorizedAccessException()
    {
        // Arrange
        var tripId = Guid.NewGuid();
        var assignedDriver = "driver-456";
        var anotherDriver = "driver-999";
        
        var dummyTrip = new Trip(
            Guid.NewGuid(),
            "Quan 1", "Quan 3", 10.7769m, 106.7009m, 10.7850m, 106.6821m,
            VehicleType.Car4, 5, 15, 50000
        );
        dummyTrip.AcceptTrip(assignedDriver);

        _tripRepositoryMock.Setup(repo => repo.GetByIdAsync(tripId))
                           .ReturnsAsync(dummyTrip);

        // Act & Assert
        Func<Task> act = async () => await _tripService.PickupTripAsync(tripId, anotherDriver);

        await act.Should().ThrowAsync<UnauthorizedAccessException>()
                 .WithMessage("Tài xế không có quyền thao tác chuyến này.");

        _tripRepositoryMock.Verify(repo => repo.UpdateAsync(It.IsAny<Trip>()), Times.Never);
    }

    [Fact]
    public async Task RateTripAsync_WhenTripExists_ShouldRateSuccessfully()
    {
        // Arrange
        var tripId = Guid.NewGuid();
        var driverId = "driver-456";
        int rating = 5;
        
        var dummyTrip = new Trip(
            Guid.NewGuid(),
            "Quan 1", "Quan 3", 10.7769m, 106.7009m, 10.7850m, 106.6821m,
            VehicleType.Car4, 5, 15, 50000
        );

        dummyTrip.AcceptTrip(driverId);
        dummyTrip.PickupRider();
        dummyTrip.CompleteTrip(rating);

        _tripRepositoryMock.Setup(repo => repo.GetByIdAsync(tripId))
                           .ReturnsAsync(dummyTrip);
        _tripRepositoryMock.Setup(repo => repo.UpdateAsync(It.IsAny<Trip>()))
                           .Returns(Task.CompletedTask);
        _tripRepositoryMock.Setup(repo => repo.SaveChangesAsync())
                           .Returns(Task.CompletedTask);

        // Act
        await _tripService.RateTripAsync(tripId, rating);

        // Assert
        dummyTrip.Rating.Should().Be(rating);
        _tripRepositoryMock.Verify(repo => repo.UpdateAsync(dummyTrip), Times.Once);
        _tripRepositoryMock.Verify(repo => repo.SaveChangesAsync(), Times.Once);
    }
}