using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging; // <-- Bổ sung
using SwiftRide.Events;
using TripService.Application.DTOs;
using TripService.Application.Interfaces;
using TripService.Domain;

namespace TripService.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TripsController : ControllerBase
{
    private readonly ITripService _tripService;
    private readonly ITripRepository _tripRepository;
    private readonly ILogger<TripsController> _logger; // <-- Thêm Logger

    public TripsController(
        ITripService tripService, 
        ITripRepository tripRepository,
        ILogger<TripsController> logger) // <-- Inject Logger
    {
        _tripService = tripService;
        _tripRepository = tripRepository;
        _logger = logger;
    }

    // 1. Rider tạo chuyến đi mới
    [HttpPost]
    public async Task<IActionResult> CreateTrip([FromBody] CreateTripRequest request)
    {
        if (!Enum.IsDefined(typeof(VehicleType), request.VehicleType))
        {
            return BadRequest(new { message = "Loại xe không hợp lệ." });
        }

        var result = await _tripService.CreateTripAsync(request);

        // --- IN THÔNG BÁO RA CONSOLE ---
        _logger.LogInformation("==> [SUCCESS] Rider {RiderId} đã tạo chuyến đi thành công! TripId: {TripId}", request.RiderId, result.TripId);

        return Ok(new { message = "Tạo chuyến đi thành công", tripId = result.TripId });
    }

    // 2. Lấy thông tin chuyến đi theo TripId
    // [HttpGet("{id:guid}")]
    // public async Task<IActionResult> GetTripById(Guid id)
    // {
    //     var response = await _tripService.GetTripByIdAsync(id);
    //     if (response == null) 
    //     {
    //         _logger.LogWarning("==> [WARN] Không tìm thấy chuyến đi với TripId: {TripId}", id);
    //         return NotFound(new { message = "Không tìm thấy chuyến đi." });
    //     }

    //     // --- IN THÔNG BÁO RA CONSOLE ---
    //     _logger.LogInformation("==> [SUCCESS] Đã truy vấn thành công thông tin chuyến đi TripId: {TripId} | Status: {Status}", id, response.Status);

    //     return Ok(response);
    // }

    [HttpGet("{id:guid}")]
public async Task<IActionResult> GetTripById(Guid id)
{
    _logger.LogInformation("==> [GET TRIP] Đang tìm TripId: {TripId}", id);

    var response = await _tripService.GetTripByIdAsync(id);
    if (response == null) 
    {
        _logger.LogWarning("==> [GET TRIP FAILED] Không tìm thấy TripId: {TripId} trong CSDL!", id);
        return NotFound(new { message = $"Không tìm thấy chuyến đi có ID: {id}" });
    }

    return Ok(response);
}

    // 3. Tài xế chấp nhận chuyến đi
    [HttpPost("{id:guid}/driver-accept")]
    public async Task<IActionResult> AcceptTrip(
        Guid id,
        [FromBody] DriverAcceptRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.DriverId))
        {
            return BadRequest(new { message = "DriverId không được để trống." });
        }

        var trip = await _tripRepository.GetByIdAsync(id);
        if (trip is null)
        {
            return NotFound(new { message = "Không tìm thấy chuyến đi." });
        }

        if (trip.Status != "Requested")
        {
            return Conflict(new { message = $"Chuyến đang ở trạng thái {trip.Status}." });
        }

        if (!string.Equals(trip.DriverId, request.DriverId, StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(new { message = "Chuyến này không được đề xuất cho tài xế này." });
        }

        trip.AcceptTrip(request.DriverId);
        await _tripRepository.UpdateAsync(trip);
        await _tripRepository.SaveChangesAsync();

        // --- IN THÔNG BÁO RA CONSOLE ---
        _logger.LogInformation("==> [SUCCESS] Tài xế {DriverId} đã chấp nhận chuyến đi {TripId}!", request.DriverId, trip.TripId);

        return Ok(new
        {
            message = "Tài xế đã nhận chuyến.",
            tripId = trip.TripId,
            driverId = trip.DriverId,
            status = trip.Status
        });
    }
}