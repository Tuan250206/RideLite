using MatchingService.Application.DTOs;
using MatchingService.Application.Interfaces;
using MatchingService.Domain;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver.GeoJsonObjectModel;
using SwiftRide.Events;

namespace MatchingService.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DriversController : ControllerBase
{
    private readonly IDriverRepository _driverRepository;
    private readonly ITripEventPublisher _tripEventPublisher;

    public DriversController(
        IDriverRepository driverRepository,
        ITripEventPublisher tripEventPublisher)
    {
        _driverRepository = driverRepository;
        _tripEventPublisher = tripEventPublisher;
    }

    // GET: api/Drivers/available
    [HttpGet("available")]
    public async Task<IActionResult> GetAvailableDrivers()
    {
        var drivers = await _driverRepository.GetAvailableDriversAsync();

        return Ok(drivers);
    }

    [HttpGet("{driverId}")]
    public async Task<IActionResult> GetDriverById(string driverId)
    {
        var driver = await _driverRepository.GetDriverByIdAsync(driverId);
        if (driver is null) return NotFound("Không tìm thấy tài xế.");

        return Ok(new
        {
            driver.DriverId,
            driver.FullName,
            driver.VehicleType,
            driver.LicensePlate
        });
    }

    // POST: api/Drivers
    [HttpPost]
    public async Task<IActionResult> CreateDriver(
        [FromBody] CreateDriverRequest request)
    {
        // Kiểm tra coordinates
        if (request.Location == null ||
            request.Location.Coordinates == null ||
            request.Location.Coordinates.Length != 2)
        {
            return BadRequest(
                "Location.coordinates phải có dạng [longitude, latitude].");
        }

        // GeoJSON:
        // coordinates[0] = longitude
        // coordinates[1] = latitude
        var longitude = request.Location.Coordinates[0];
        var latitude = request.Location.Coordinates[1];


        var existing = await _driverRepository.GetDriverByIdAsync(request.DriverId);
        if (existing is not null)
            return Conflict("DriverId đã tồn tại");

        var driver = new Driver
        {
            DriverId = request.DriverId,
            FullName = request.FullName,
            Phone = request.Phone,
            VehicleType = request.VehicleType,
            LicensePlate = request.LicensePlate,
            IsAvailable = request.IsAvailable,
            Rating = request.Rating,

            Location = new GeoJsonPoint<GeoJson2DGeographicCoordinates>(
                new GeoJson2DGeographicCoordinates(
                    longitude,
                    latitude))
        };

        await _driverRepository.CreateDriverAsync(driver);

        return Ok(new
        {
            Message = "Thêm tài xế thành công!",
            Driver = driver
        });
    }

    [HttpPost("reject")]
    public async Task<IActionResult> RejectTrip(
        [FromBody] RejectDriverRequest request)
    {
        if (request.TripId == Guid.Empty)
        {
            return BadRequest(new { message = "TripId không hợp lệ." });
        }

        if (string.IsNullOrWhiteSpace(request.DriverId))
        {
            return BadRequest(new { message = "DriverId không được để trống." });
        }

        if (request.PickupLatitude is < -90 or > 90 ||
            request.PickupLongitude is < -180 or > 180)
        {
            return BadRequest(new { message = "Tọa độ điểm đón không hợp lệ." });
        }

        await _tripEventPublisher.PublishDriverRejectedAsync(new DriverRejectedEvent
        {
            TripId = request.TripId,
            DriverId = request.DriverId,
            PickupLatitude = request.PickupLatitude,
            PickupLongitude = request.PickupLongitude
        });

        return Accepted(new
        {
            message = "Đã ghi nhận từ chối chuyến.",
            tripId = request.TripId,
            driverId = request.DriverId
        });
    }

    [HttpGet]
    public async Task<IActionResult> GetDrivers()
    {
        var drivers = await _driverRepository.GetAvailableDriversAsync();

        return Ok(drivers);
    }
}