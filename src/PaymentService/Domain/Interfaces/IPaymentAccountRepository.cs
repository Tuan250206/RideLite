using PaymentService.Domain.Entities;

namespace PaymentService.Domain.Interfaces;

public interface IPaymentAccountRepository
{
    Task<PaymentAccounts?> GetByOwnerIdAsync(Guid ownerId);
    Task<PaymentAccounts?> GetByIdAsync(Guid accountId);
    Task AddPaymentAccountAsync(PaymentAccounts account);

    // Trừ tiền nguyên tử: chỉ trừ khi số dư đủ. Trả về false khi ví không đủ tiền
    // (hoặc không tìm thấy tài khoản) để tầng trên tự quyết định báo lỗi.
    Task<bool> TryDebitAsync(Guid accountId, decimal amount);

    // Cộng tiền nguyên tử.
    Task<bool> CreditAsync(Guid accountId, decimal amount);
}