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

    //2. Lấy thông tin chuyến đi theo TripId
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetTripById(Guid id)
    {
        try
        {
            var response = await _tripService.GetTripByIdAsync(id);
            if (response == null) 
            {
                _logger.LogWarning("==> [WARN] Không tìm thấy chuyến đi với TripId: {TripId}", id);
                return NotFound(new { message = "Không tìm thấy chuyến đi." });
            }

            _logger.LogInformation("==> [SUCCESS] Đã truy vấn thành công thông tin chuyến đi TripId: {TripId} | Status: {Status}", id, response.Status);

            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "==> [ERROR] Lỗi khi lấy thông tin TripId: {TripId}", id);
            return StatusCode(500, new { message = "Lỗi xử lý hệ thống", error = ex.Message });
        }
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

    // 4. Lấy danh sách các chuyến đi đang tìm tài xế (Status = "Requested")
    [HttpGet("searching")]
    public async Task<IActionResult> GetSearchingTrips()
    {
        try
        {
            // Lấy các chuyến có trạng thái là "Requested" từ database
            var searchingTrips = await _tripRepository.GetByStatusAsync("Requested"); // Hoặc dùng lệnh query phù hợp với Repository của bạn
            
            return Ok(searchingTrips);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "==> [ERROR] Lỗi khi lấy danh sách chuyến đang chờ.");
            return StatusCode(500, new { message = "Lỗi hệ thống", error = ex.Message });
        }
    }

    // 5. Tài xế đón khách (Accepted -> PickedUp)
    [HttpPost("{id:guid}/pickup")]
    public async Task<IActionResult> PickupTrip(Guid id, [FromBody] DriverActionRequest request)
    {
        var trip = await _tripRepository.GetByIdAsync(id);
        if (trip == null) return NotFound(new { message = "Không tìm thấy chuyến đi." });

        if (trip.DriverId != request.DriverId)
        {
            return Conflict(new { message = "Tài xế không có quyền thao tác chuyến này." });
        }

        try
        {
            trip.PickupRider();
            await _tripRepository.UpdateAsync(trip);
            await _tripRepository.SaveChangesAsync();

            _logger.LogInformation("==> [SUCCESS] Tài xế đã đón khách thành công cho TripId: {TripId}", id);
            return Ok(new { message = "Đã đón khách thành công.", status = trip.Status });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    // 6. Hoàn thành chuyến đi (PickedUp -> Completed)
    [HttpPost("{id:guid}/complete")]
    public async Task<IActionResult> CompleteTrip(Guid id, [FromBody] CompleteTripRequest request)
    {
        var trip = await _tripRepository.GetByIdAsync(id);
        if (trip == null) return NotFound(new { message = "Không tìm thấy chuyến đi." });

        try
        {
            trip.CompleteTrip(request.Rating);
            await _tripRepository.UpdateAsync(trip);
            await _tripRepository.SaveChangesAsync();

            _logger.LogInformation("==> [SUCCESS] Hoàn thành chuyến đi TripId: {TripId}", id);
                        
            return Ok(new { message = "Chuyến đi đã hoàn thành.", status = trip.Status });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    // 7. Đánh giá chuyến đi (Rider đánh giá sau khi hoàn thành)
    [HttpPost("{id}/rate")]
    public async Task<IActionResult> RateTrip(Guid id, [FromBody] RateTripDto dto)
    {
        try
        {
            await _tripService.RateTripAsync(id, dto.Rating);
            return Ok(new { message = "Đánh giá chuyến đi thành công!" });
        }
        catch (ArgumentOutOfRangeException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    public class RateTripDto
    {
        public int Rating { get; set; }
    }
}