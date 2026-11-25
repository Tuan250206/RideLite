using PaymentService.Application.DTOs;
using PaymentService.Application.Models;
using PaymentService.Domain.Entities;
using PaymentService.Domain.Enums;

namespace PaymentService.Application.Processors;

public interface IPaymentMethodProcessor
{
    PaymentMethod Method { get; }

    // BƯỚC 1: giữ chỗ + lấy tiền khỏi người trả (ví rider HOẶC cổng thẻ)
    Task<ChargeOutcome> ChargeAsync(PaymentRequestDto request, string idempotencyKey);

    // BƯỚC 2: trả tiền cho tài xế + sàn, ghi ledger, chốt SUCCESS
    Task<PayoutOutcome> PayoutAsync(Guid paymentId);

    // BÙ TRỪ cho BƯỚC 1: trả tiền về người trả
    Task CompensateChargeAsync(Guid paymentId);

    // giữ nguyên cho endpoint retry
    Task<PaymentResponseDto> ResolvePendingAsync(Payments payment);
}
