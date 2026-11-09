using MatchingService.Application.DTOs;
using MatchingService.Application.Interfaces;
using Matching.Domain;
using Microsoft.AspNetCore.Mvc;

namespace MatchingService.Api.Controllers;

[ApiController]
[Route("match")]
public class MatchController : ControllerBase
{
    private readonly IDriverRepository _driverRepository;

    public MatchController(IDriverRepository driverRepository)
    {
        _driverRepository = driverRepository;
    }

    [HttpPost]
    public async Task<ActionResult<MatchResponse>> Match([FromBody] MatchRequest request)
    {
        if (request.PickupLatitude < -90 || request.PickupLatitude > 90)
            return BadRequest(new { message = "PickupLatitude must be between -90 and 90." });

        if (request.PickupLongitude < -180 || request.PickupLongitude > 180)
            return BadRequest(new { message = "PickupLongitude must be between -180 and 180." });

        if (!Enum.IsDefined(typeof(VehicleType), request.VehicleType))
            return BadRequest(new { message = "VehicleType is invalid." });

        var driver = await _driverRepository.FindNearestDriverAsync(
            request.PickupLatitude,
            request.PickupLongitude,
            request.VehicleType);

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