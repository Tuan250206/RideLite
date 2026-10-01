using PaymentService.Domain.Entities;

namespace PaymentService.Domain.Interfaces;

public interface IPaymentAccountRepository
{
    Task<PaymentAccounts?> GetByOwnerIdAsync(Guid ownerId);
    Task<PaymentAccounts?> GetByIdAsync(Guid accountId);
    Task AddPaymentAccountAsync(PaymentAccounts account);
    Task UpdateBalanceAsync(Guid accountId, decimal newBalance);
}