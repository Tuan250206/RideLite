using MatchingService.DTOs;
using MatchingService.Services;
using Microsoft.AspNetCore.Mvc;

namespace MatchingService.Controllers;

[ApiController]
[Route("match")]
public class MatchController : ControllerBase
{
    private readonly MongoDbService _mongoDbService;

    public MatchController(MongoDbService mongoDbService)
    {
        _mongoDbService = mongoDbService;
    }

    [HttpPost]
    public async Task<ActionResult<MatchResponse>> Match([FromBody] MatchRequest request)
    {
        if (request.PickupLatitude < -90 || request.PickupLatitude > 90)
            return BadRequest(new { message = "PickupLatitude must be between -90 and 90." });

        if (request.PickupLongitude < -180 || request.PickupLongitude > 180)
            return BadRequest(new { message = "PickupLongitude must be between -180 and 180." });

        var driver = await _mongoDbService.FindNearestDriverAsync(
            request.PickupLatitude,
            request.PickupLongitude);

        if (driver is null)
        {
            return Ok(new MatchResponse
            {
                Success = false,
                Message = "No available driver found."
            });
        }

        return Ok(new MatchResponse
        {
            Success = true,
            DriverId = driver.DriverId,
            DriverName = driver.FullName,
            VehicleType = driver.VehicleType,
            LicensePlate = driver.LicensePlate,
            Message = "Driver matched successfully."
        });
    }
}