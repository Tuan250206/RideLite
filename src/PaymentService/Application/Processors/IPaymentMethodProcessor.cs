using PaymentService.Application.DTOs;
using PaymentService.Domain.Entities;
using PaymentService.Domain.Enums;

namespace PaymentService.Application.Processors;

// Mỗi phương thức thanh toán (WALLET / CARD) là một "sản phẩm" cụ thể
// do PaymentMethodProcessorFactory tạo ra.
public interface IPaymentMethodProcessor
{
    PaymentMethod Method { get; }

    // Thanh toán mới cho một chuyến đi.
    Task<PaymentResponseDto> ProcessAsync(
        PaymentRequestDto request,
        string idempotencyKey);

    // Xử lý lại giao dịch đang PENDING (dùng cho endpoint retry).
    Task<PaymentResponseDto> ResolvePendingAsync(Payments payment);
}