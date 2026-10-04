using PaymentService.Application.DTOs;

namespace PaymentService.Application.Interfaces;

public interface IPaymentAccountService
{
    Task<PaymentAccountResponseDto> CreatePaymentAccountAsync(CreatePaymentAccountRequestDto request);
    Task<PaymentAccountResponseDto?> GetPaymentAccountByIdAsync(Guid accountId);
    Task<PaymentAccountResponseDto?> GetPaymentAccountByOwnerIdAsync(Guid ownerId);
    Task<PaymentAccountResponseDto?> TopUpBalanceAsync(Guid accountId, decimal amount);
}