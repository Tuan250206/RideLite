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

    // Hồi sinh một giao dịch FAILED về PENDING để cho phép thanh toán lại.
    // Trả true nếu request này là request DUY NHẤT đổi được trạng thái.
    Task<bool> TryReclaimFailedAsync(Guid paymentId);

    // Nguyên tử: chỉ MỘT request chuyển được SUCCESS -> REFUNDING.
    // Dùng làm "chốt chỗ" trước khi hoàn tiền, để request thứ hai không thể
    // bước vào vòng lặp hoàn tiền lần nữa (kể cả khi request đầu đã chết giữa đường).
    Task<bool> TryStartRefundAsync(Guid paymentId);

    // Cập nhật kết quả từ cổng thanh toán (status + mã giao dịch).
    Task UpdateGatewayResultAsync(Guid paymentId, string status, string? gatewayTransactionId);
    
    // Đổi trạng thái + đẩy event vào outbox trong CÙNG một lệnh ghi nguyên tử.
    Task UpdateStatusWithEventAsync(Guid paymentId, string status, PendingPaymentEvent pendingEvent, string? gatewayTransactionId = null);

    // Lấy các payment còn event chưa gửi (worker dùng).
    Task<List<Payments>> GetWithPendingEventsAsync(CancellationToken ct = default);

    // Rút event khỏi outbox sau khi publish thành công.
    Task RemovePendingEventAsync(Guid paymentId, Guid eventId, CancellationToken ct = default);
    Task IncrementRetryCountAsync(Guid paymentId, int retryCount);
}