using PaymentService.Domain.Entities;

namespace PaymentService.Domain.Interfaces;

public interface ILedgerEntryRepository
{
    Task AddLedgerEntryAsync(LedgerEntries entry);
    Task<List<LedgerEntries>> GetByPaymentIdAsync(Guid paymentId);
}