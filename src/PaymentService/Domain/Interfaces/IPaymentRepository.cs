using PaymentService.Domain.Entities;

namespace PaymentService.Domain.Interfaces;

public interface IPaymentRepository
{
    Task<Payments?> GetByIdAsync(Guid paymentId);
    Task<Payments?> GetByIdempotencyKeyAsync(string idempotencyKey);
    //k dc dung trong luong vi da bi TryClaimPaymentAsync THAY THE
    Task AddPaymentAsync(Payments payment);
    Task UpdateStatusAsync(Guid paymentId, string status);
    // Thử "chiếm chỗ" bằng IdempotencyKey. 
    // Trả true nếu chiếm được; false nếu đã có người chiếm (trùng khoá).
    Task<bool> TryClaimPaymentAsync(Payments payment);
    // Cập nhật kết quả từ cổng thanh toán (status + mã giao dịch).
    Task UpdateGatewayResultAsync(Guid paymentId, string status, string? gatewayTransactionId);
}