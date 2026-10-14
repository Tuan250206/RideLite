using MatchingService.DTOs;
using MatchingService.Models;
using MatchingService.Services;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver.GeoJsonObjectModel;

namespace MatchingService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DriversController : ControllerBase
{
    private readonly MongoDbService _mongoDbService;

    public DriversController(MongoDbService mongoDbService)
    {
        _mongoDbService = mongoDbService;
    }

    // GET: api/Drivers/available
    [HttpGet("available")]
    public async Task<IActionResult> GetAvailableDrivers()
    {
        var drivers = await _mongoDbService.GetAvailableDriversAsync();

        return Ok(drivers);
    }

    [HttpGet("{driverId}")]
    public async Task<IActionResult> GetDriverById(string driverId)
    {
        var driver = await _mongoDbService.GetDriverByIdAsync(driverId);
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


        var existing = await _mongoDbService.GetDriverByIdAsync(request.DriverId);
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

        await _mongoDbService.CreateDriverAsync(driver);

        return Ok(new
        {
            Message = "Thêm tài xế thành công!",
            Driver = driver
        });
    }

    [HttpGet]
    public async Task<IActionResult> GetDrivers()
    {
        var drivers = await _mongoDbService.GetAvailableDriversAsync();

        return Ok(drivers);
    }
}