using PaymentService.Domain.Entities;

namespace PaymentService.Domain.Interfaces;

public interface IPaymentRepository
{
    Task<Payments?> GetByIdAsync(Guid paymentId);
    Task<Payments?> GetByIdempotencyKeyAsync(string idempotencyKey);
    Task AddPaymentAsync(Payments payment);
    Task UpdateStatusAsync(Guid paymentId, string status);
}