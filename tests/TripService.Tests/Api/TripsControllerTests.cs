using FluentAssertions;
using MassTransit;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;
using TripService.Api.Controllers;
using TripService.Application.Interfaces;
using TripService.Domain;
using TripService.Application.DTOs;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace TripService.Tests.Api;

public class TripsControllerTests
{
    private readonly Mock<ITripService> _tripServiceMock;
    private readonly Mock<ITripRepository> _tripRepositoryMock;
    private readonly Mock<ILogger<TripsController>> _loggerMock;
    private readonly Mock<IPublishEndpoint> _publishEndpointMock;
    private readonly TripsController _controller;

    public TripsControllerTests()
    {
        _tripServiceMock = new Mock<ITripService>();
        _tripRepositoryMock = new Mock<ITripRepository>();
        _loggerMock = new Mock<ILogger<TripsController>>();
        _publishEndpointMock = new Mock<IPublishEndpoint>();
        
        _controller = new TripsController(
            _tripServiceMock.Object, 
            _tripRepositoryMock.Object, 
            _loggerMock.Object,
            _publishEndpointMock.Object
        );
    }

    [Fact]
    public async Task AcceptTrip_WhenServiceSucceeds_ShouldReturnOk()
    {
        // Arrange
        var tripId = Guid.NewGuid();
        var driverId = "driver-123";
        var requestDto = new DriverAcceptRequest { DriverId = driverId };
        var cancellationToken = CancellationToken.None;

        var dummyTrip = new Trip(
            tripId, "Quan 1", "Quan 3", 10, 10, 11, 11,
            VehicleType.Car4, 5, 15, 50000
        );

        // Thiết lập qua Reflection để vượt qua các điều kiện kiểm tra trong Controller
        typeof(Trip).GetProperty("PaymentMethodSelected")?.SetValue(dummyTrip, true);
        typeof(Trip).GetProperty("DriverId")?.SetValue(dummyTrip, driverId);

        _tripRepositoryMock.Setup(repo => repo.GetByIdAsync(tripId))
                           .ReturnsAsync(dummyTrip);
        _tripRepositoryMock.Setup(repo => repo.UpdateAsync(It.IsAny<Trip>()))
                           .Returns(Task.CompletedTask);
        _tripRepositoryMock.Setup(repo => repo.SaveChangesAsync())
                           .Returns(Task.CompletedTask);

        // Act
        var result = await _controller.AcceptTrip(tripId, requestDto, cancellationToken);

        // Assert
        result.Should().BeOfType<OkObjectResult>();
        // Kiểm tra xem Repository có được gọi để cập nhật và lưu thay đổi hay không
        _tripRepositoryMock.Verify(repo => repo.UpdateAsync(dummyTrip), Times.Once);
        _tripRepositoryMock.Verify(repo => repo.SaveChangesAsync(), Times.Once); 
    }

    [Fact]
    public async Task CompleteTrip_WhenTripNotFound_ShouldReturnNotFound()
    {
        // Arrange
        var tripId = Guid.NewGuid();
        var requestDto = new CompleteTripRequest { Rating = 5 };
        var cancellationToken = CancellationToken.None;

        // Giả lập Repository trả về null hoặc Service ném lỗi, 
        // và Controller bắt lại để trả về NotFoundResult (hoặc ObjectResult)
        _tripServiceMock.Setup(service => service.CompleteTripAsync(tripId, requestDto.Rating))
                        .ThrowsAsync(new KeyNotFoundException("Không tìm thấy chuyến đi."));

        // Act
        var result = await _controller.CompleteTrip(tripId, requestDto, cancellationToken);

        // Assert: Kiểm tra Controller trả về mã Not Found (404) thay vì bắt Exception
        result.Should().BeAssignableTo<IStatusCodeActionResult>();
        (result as IStatusCodeActionResult)?.StatusCode.Should().Be(404);
    }
}