using MassTransit;
using PaymentService.Application.DTOs;
using PaymentService.Application.Events;
using PaymentService.Application.Interfaces;
using PaymentService.Domain.Enums;
using SwiftRide.Events;
using Microsoft.Extensions.Logging;

namespace PaymentService.Infrastructure.Messaging.Consumers;

public class TripCompletedConsumer : IConsumer<TripCompletedEvent>
{
    private readonly IPaymentService _paymentService;
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ILogger<TripCompletedConsumer> _logger;

    public TripCompletedConsumer(
        IPaymentService paymentService,
        IPublishEndpoint publishEndpoint,
        ILogger<TripCompletedConsumer> logger)
    {
        _paymentService = paymentService;
        _publishEndpoint = publishEndpoint;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<TripCompletedEvent> context)
    {
        var eventData = context.Message;

        _logger.LogInformation(
            "Nhận TripCompletedEvent: TripId={TripId}, RiderId={RiderId}, DriverId={DriverId}, FinalFare={FinalFare}",
            eventData.TripId, eventData.RiderId, eventData.DriverId, eventData.FinalFare);

        // ------------------------------------------------------------------
        // Bước 1: Kiểm tra dữ liệu.
        // Đây là lỗi NGHIỆP VỤ (dữ liệu sai), retry cũng không giải quyết được
        // -> publish trực tiếp vì chưa tạo bản ghi payment nào trong DB để lưu outbox.
        // ------------------------------------------------------------------
        if (eventData.TripId == Guid.Empty)
        {
            await PublishFailedAsync(context, "TripId rỗng.");
            return;
        }

        if (eventData.FinalFare <= 0)
        {
            // Xảy ra khi bên TripService chưa tính được giá cuốc (FinalFare mặc định = 0).
            await PublishFailedAsync(
                context,
                $"FinalFare không hợp lệ ({eventData.FinalFare}): không thể thu tiền cuốc xe.");
            return;
        }

        // DriverId do MatchingService sinh ra dưới dạng chuỗi tự do
        // (ví dụ "DRIVER_Q5_01"), nên KHÔNG được ép sang GUID: ép sẽ từ chối
        // mọi tài xế thật và không chuyến nào thanh toán được.
        if (string.IsNullOrWhiteSpace(eventData.DriverId))
        {
            await PublishFailedAsync(
                context,
                "DriverId rỗng nên không tra được ví tài xế.");
            return;
        }

        var paymentRequest = new PaymentRequestDto(
            TripId: eventData.TripId,
            RiderId: eventData.RiderId,
            DriverId: eventData.DriverId,
            Amount: eventData.FinalFare,
            Method: Enum.TryParse<PaymentMethod>(
                eventData.PaymentMethod,
                ignoreCase: true,
                out var paymentMethod)
                ? paymentMethod
                : PaymentMethod.WALLET,
            TipAmount: 0m,
            PaymentToken: eventData.PaymentToken);

        // ------------------------------------------------------------------
        // Bước 2: Xử lý thanh toán.
        // ------------------------------------------------------------------
        PaymentResponseDto result;

        try
        {
            result = await _paymentService.ProcessTripPaymentAsync(paymentRequest);
        }
        catch (KeyNotFoundException ex)
        {
            // Thiếu tài khoản ví (rider/driver/system chưa được tạo) -> lỗi dữ liệu.
            // Chưa có bản ghi payment được tạo/cập nhật trong DB -> publish trực tiếp.
            _logger.LogWarning(
                ex, "Không tìm thấy tài khoản ví để thanh toán TripId {TripId}", eventData.TripId);
            await PublishFailedAsync(context, ex.Message);
            return;
        }
        catch (ArgumentException ex)
        {
            // Tham số không hợp lệ -> lỗi dữ liệu.
            _logger.LogWarning(
                ex, "Dữ liệu thanh toán không hợp lệ cho TripId {TripId}", eventData.TripId);
            await PublishFailedAsync(context, ex.Message);
            return;
        }

        // Các exception khác (mất kết nối Mongo, timeout, lỗi mạng...) được CỐ TÌNH
        // không bắt ở đây: để MassTransit retry rồi chuyển message sang error queue.
        // Nếu bắt và báo PaymentFailed, ta có thể báo sai trong khi tiền ĐÃ bị trừ.

        // ------------------------------------------------------------------
        // Bước 3: Báo kết quả cho các service khác.
        // ------------------------------------------------------------------
        if (result.Status == "SUCCESS")
        {
            _logger.LogInformation(
                "Thanh toán thành công TripId {TripId}, PaymentId {PaymentId}",
                eventData.TripId, result.PaymentId);
            return;
        }

        if (result.Status == "PENDING")
        {
            // Ví dụ giao dịch thẻ đang chờ cổng xác nhận: chưa có kết quả cuối cùng,
            // không được báo thành công lẫn thất bại.
            _logger.LogInformation(
                "Giao dịch TripId {TripId} đang PENDING, chờ xác nhận từ cổng thanh toán.",
                eventData.TripId);
            return;
        }

        // Nhánh FAILED hoặc các trạng thái khác: event thất bại đã được lưu vào PendingEvents,
        // kết thúc consumer mà không publish thêm lần nữa.
        _logger.LogWarning(
            "Thanh toán thất bại TripId {TripId} (trạng thái {Status}): {Message}. Event lỗi đã vào outbox.",
            eventData.TripId, result.Status, result.Message);
    }

    private Task PublishFailedAsync(
        ConsumeContext<TripCompletedEvent> context,
        string reason)
    {
        _logger.LogWarning(
            "Từ chối thanh toán TripId {TripId}: {Reason}",
            context.Message.TripId, reason);

        return _publishEndpoint.Publish(new PaymentFailedEvent
        {
            TripId = context.Message.TripId,
            RiderId = context.Message.RiderId,
            Amount = context.Message.FinalFare,
            Reason = reason
        });
    }
}
