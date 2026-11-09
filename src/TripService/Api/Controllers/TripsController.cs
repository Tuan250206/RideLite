using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging; // <-- Bổ sung
using MassTransit;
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
    private readonly IPublishEndpoint _publishEndpoint;

    public TripsController(
        ITripService tripService, 
        ITripRepository tripRepository,
        ILogger<TripsController> logger,
        IPublishEndpoint publishEndpoint)
    {
        _tripService = tripService;
        _tripRepository = tripRepository;
        _logger = logger;
        _publishEndpoint = publishEndpoint;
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

    [HttpPost("{id:guid}/payment-method")]
    public async Task<IActionResult> SelectPaymentMethod(
        Guid id,
        [FromBody] ConfirmPaymentRequest request)
    {
        try
        {
            await _tripService.SelectPaymentMethodAsync(
                id,
                request.PaymentMethod,
                request.PaymentToken);
            return Ok(new { message = "Đã chọn phương thức thanh toán." });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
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
        [FromBody] DriverAcceptRequest request,
        CancellationToken cancellationToken) // Thêm CancellationToken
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

        if (!trip.PaymentMethodSelected)
        {
            return Conflict(new { message = "Rider chưa chọn phương thức thanh toán." });
        }

        if (!string.Equals(trip.DriverId, request.DriverId, StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(new { message = "Chuyến này không được đề xuất cho tài xế này." });
        }

        trip.AcceptTrip(request.DriverId);
        await _tripRepository.UpdateAsync(trip);
        await _tripRepository.SaveChangesAsync();

        // KHÔNG publish DriverMatchedEvent o day: Trip cung consume chinh event nay
        // (DriverMatchedConsumer -> UpdatePricing) nen gia that se bi ghi de ve 0.
        // Matching da set tai xe sang ban ngay tai buoc match.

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

    [HttpPost("{id:guid}/driver-cancel")]
    public async Task<IActionResult> CancelTripByDriver(
        Guid id,
        [FromBody] DriverCancelRequest request,
        CancellationToken cancellationToken)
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

        if (!string.Equals(trip.DriverId, request.DriverId, StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(new { message = "Tài xế không có quyền hủy chuyến này." });
        }

        if (trip.Status is not ("Accepted" or "PickedUp"))
        {
            return Conflict(new { message = $"Không thể hủy chuyến ở trạng thái {trip.Status}." });
        }

        trip.CancelTrip("Tài xế đã hủy chuyến.");
        await _tripRepository.UpdateAsync(trip);
        await _tripRepository.SaveChangesAsync();

        await _publishEndpoint.Publish(new DriverTripCancelledEvent
        {
            TripId = trip.TripId,
            DriverId = request.DriverId
        }, cancellationToken);

        _logger.LogInformation(
            "Tài xế {DriverId} đã hủy chuyến {TripId}",
            request.DriverId,
            trip.TripId);

        return Ok(new { message = "Đã hủy chuyến.", status = trip.Status });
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

    [HttpGet("driver/{driverId}/active")]
    public async Task<IActionResult> GetActiveTripsForDriver(string driverId)
    {
        if (string.IsNullOrWhiteSpace(driverId))
        {
            return BadRequest(new { message = "DriverId không được để trống." });
        }

        try
        {
            var trips = await _tripRepository.GetActiveByDriverIdAsync(driverId);
            return Ok(trips);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi lấy chuyến đang hoạt động của tài xế {DriverId}", driverId);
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
    public async Task<IActionResult> CompleteTrip(Guid id, [FromBody] CompleteTripRequest request, CancellationToken cancellationToken)
    {
        var trip = await _tripRepository.GetByIdAsync(id);
        if (trip == null) return NotFound(new { message = "Không tìm thấy chuyến đi." });

        try
        {
            trip.CompleteTrip(request.Rating);
            await _tripRepository.UpdateAsync(trip);
            await _tripRepository.SaveChangesAsync();

            // TripCompletedEvent da duoc ghi vao Outbox trong UpdateAsync (du RiderId + FinalFare)
            // => khong publish truc tiep o day nua, tranh gui trung event voi gia 0.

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

    // 8. Rider hủy chuyến đi (hoặc từ chối giá cước)
    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> CancelTripByRider(
        Guid id,
        [FromBody] RiderCancelRequest? request,
        CancellationToken cancellationToken)
    {
        var trip = await _tripRepository.GetByIdAsync(id);
        if (trip is null)
        {
            return NotFound(new { message = "Không tìm thấy chuyến đi." });
        }

        // Kiểm tra nếu chuyến đã hoàn thành hoặc đã hủy trước đó thì không cho hủy nữa
        if (trip.Status is "Completed" or "Cancelled")
        {
            return Conflict(new { message = $"Không thể hủy chuyến ở trạng thái {trip.Status}." });
        }

        // Cập nhật trạng thái chuyến đi thành Cancelled trong database
        trip.CancelTrip(request?.Reason ?? "Rider cancelled the trip");
        await _tripRepository.UpdateAsync(trip);
        await _tripRepository.SaveChangesAsync();

        // Bắn sự kiện qua MassTransit để MatchingService biết và trả trạng thái tài xế về rảnh (nếu đã được gán)
        await _publishEndpoint.Publish(new DriverTripCancelledEvent
        {
            TripId = trip.TripId,
            DriverId = trip.DriverId ?? string.Empty
        }, cancellationToken);

        _logger.LogInformation("==> [SUCCESS] Rider đã hủy chuyến đi {TripId}", trip.TripId);

        return Ok(new { message = "Đã hủy chuyến thành công.", status = trip.Status });
    }
}