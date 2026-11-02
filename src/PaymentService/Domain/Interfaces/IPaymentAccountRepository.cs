using PaymentService.Domain.Entities;

namespace PaymentService.Domain.Interfaces;

public interface IPaymentAccountRepository
{
    // Tra ví theo ID của bên ngoài (rider_id / driver_id / system_id): kiểu chuỗi
    // vì đây là khóa ngoại sang service khác, không phải GUID của PaymentService.
    Task<PaymentAccounts?> GetByOwnerIdAsync(string ownerId);
    Task<PaymentAccounts?> GetByIdAsync(Guid accountId);
    Task AddPaymentAccountAsync(PaymentAccounts account);

    // Trừ tiền nguyên tử: chỉ trừ khi số dư đủ. Trả về false khi ví không đủ tiền
    // (hoặc không tìm thấy tài khoản) để tầng trên tự quyết định báo lỗi.
    Task<bool> TryDebitAsync(Guid accountId, decimal amount);

    // Cộng tiền nguyên tử.
    Task<bool> CreditAsync(Guid accountId, decimal amount);
}