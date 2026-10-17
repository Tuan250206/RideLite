using PaymentService.Application.DTOs;

namespace PaymentService.Application.Interfaces;

public interface IPaymentService
{
    Task<PaymentResponseDto> ProcessTripPaymentAsync(PaymentRequestDto request);
    Task<PaymentResponseDto> RefundAsync(Guid paymentId);
    Task<PaymentResponseDto> RetryPaymentAsync(Guid paymentId);
}