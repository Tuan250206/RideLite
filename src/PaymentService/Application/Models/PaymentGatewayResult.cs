namespace PaymentService.Application.Models;

// Trạng thái cổng thanh toán trả về (ánh xạ từ gateway bên ngoài)
// succeeded                          -> SUCCEEDED
// failed/declined                    -> FAILED
// processing/timeout/requires_action -> PENDING
public enum PaymentGatewayStatus
{
    SUCCEEDED,
    FAILED,
    PENDING
}

// Kết quả 1 lần gọi gateway.
// GatewayTransactionId: mã giao dịch phía gateway (dùng để retry/refund thật),
// KHÔNG chứa số thẻ/CVV.
public record PaymentGatewayResult(
    PaymentGatewayStatus Status,
    string? GatewayTransactionId = null,
    string? FailureReason = null
);