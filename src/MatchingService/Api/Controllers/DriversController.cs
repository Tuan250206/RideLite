using MatchingService.Application.DTOs;
using MatchingService.Application.Interfaces;
using MatchingService.Domain;
using Matching.Domain;
using MassTransit;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver.GeoJsonObjectModel;
using SwiftRide.Events;

namespace MatchingService.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DriversController : ControllerBase
{
    private readonly IDriverRepository _driverRepository;
    private readonly IPublishEndpoint _publishEndpoint;

    public DriversController(
        IDriverRepository driverRepository,
        IPublishEndpoint publishEndpoint)
    {
        _driverRepository = driverRepository;
        _publishEndpoint = publishEndpoint;
    }

    // GET: api/Drivers/available
    [HttpGet("available")]
    public async Task<IActionResult> GetAvailableDrivers()
    {
        var drivers = await _driverRepository.GetAvailableDriversAsync();

        return Ok(drivers);
    }

    [HttpGet("all")]
    public async Task<IActionResult> GetAllDrivers()
    {
        var drivers = await _driverRepository.GetAllDriversAsync();
        return Ok(drivers.Select(driver => new
        {
            driver.DriverId,
            driver.FullName,
            driver.VehicleType,
            driver.IsAvailable
        }));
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
        if (!Enum.TryParse<VehicleType>(
                request.VehicleType,
                ignoreCase: true,
                out var vehicleType) ||
            !Enum.IsDefined(typeof(VehicleType), vehicleType))
        {
            return BadRequest(new
            {
                message = "VehicleType phải là Bike, Car4 hoặc Car7."
            });
        }

        // Kiểm tra coordinates
        if (request.Location == null ||
            request.Location.Coordinates == null ||
            request.Location.Coordinates.Length != 2)
        {
            return BadRequest(
                "Location.coordinates phải có dạng [longitude, latitude].");
        }
        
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
            VehicleType = vehicleType.ToString(),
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

        if (!Enum.IsDefined(typeof(VehicleType), request.VehicleType))
        {
            return BadRequest(new { message = "Loại xe không hợp lệ." });
        }

        await _publishEndpoint.Publish(new DriverRejectedEvent
        {
            TripId = request.TripId,
            DriverId = request.DriverId,
            PickupLatitude = request.PickupLatitude,
            PickupLongitude = request.PickupLongitude,
            VehicleType = request.VehicleType,
            Distance = request.Distance,
            EstimatedTime = request.EstimatedTime,
            FinalFare = request.FinalFare
        }, HttpContext.RequestAborted);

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