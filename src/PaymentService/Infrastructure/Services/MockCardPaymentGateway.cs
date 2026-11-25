using PaymentService.Application.Interfaces;
using PaymentService.Application.Models;

namespace PaymentService.Infrastructure.Services;

public class MockCardPaymentGateway : IPaymentGateway
{
    public async Task<PaymentGatewayResult> ChargeCardAsync(string paymentToken, decimal amount)
    {
        // Chờ 0.5s giả vờ như đang gửi tín hiệu qua internet tới ngân hàng
        await Task.Delay(500);

        if (string.IsNullOrWhiteSpace(paymentToken))
        {
            return new PaymentGatewayResult(
                PaymentGatewayStatus.FAILED,
                null,
                "Thieu payment token");
        }

        // Nếu số tiền cuốc xe trên 50 triệu: Giả vờ thẻ hết hạn mức -> Thất bại
        if (amount > 50_000_000)
            return new PaymentGatewayResult(
                PaymentGatewayStatus.FAILED,
                null,
                "The vuot han muc"
            );

        // Token đặc biệt mô phỏng giao dịch ngân hàng CHƯA trả kết quả cuối
        // (chỉ là cách test, không phải logic retry thật)
        if (paymentToken == "token_pending")
        {
            return new PaymentGatewayResult(
                PaymentGatewayStatus.PENDING,
                $"txn_{Guid.NewGuid():N}");
        }

        if (paymentToken == "token_always_pending")
        {
            return new PaymentGatewayResult(
                PaymentGatewayStatus.PENDING,
                $"txn_pending_{Guid.NewGuid():N}");
        }

        // Mặc định: thành công
        return new PaymentGatewayResult(
            PaymentGatewayStatus.SUCCEEDED,
            $"txn_{Guid.NewGuid():N}");
    }
    public async Task<bool> RefundCardAsync(Guid paymentId, decimal amount)
    {
        await Task.Delay(300);

        if (paymentId == Guid.Empty)
        {
            return false;
        }

        if (amount <= 0)
        {
            return false;
        }

        return true;
    }
    
    public async Task<PaymentGatewayResult> GetChargeStatusAsync(string gatewayTransactionId)
    {
        await Task.Delay(300);

        if (string.IsNullOrEmpty(gatewayTransactionId))
        {
            return new PaymentGatewayResult(PaymentGatewayStatus.FAILED, null, "Mã giao dịch không hợp lệ.");
        }

        // MOCK LOGIC: 
        // Nếu mã chứa chữ "fail" -> trả về FAILED
        // Mặc định -> trả về SUCCEEDED (giả định sau khi PENDING khách đã xác thực thành công)
        if (gatewayTransactionId.Contains("fail"))
        {
            return new PaymentGatewayResult(PaymentGatewayStatus.FAILED, gatewayTransactionId, "Giao dịch bị từ chối.");
        }

        if (gatewayTransactionId.Contains("pending"))
        {
            return new PaymentGatewayResult(PaymentGatewayStatus.PENDING, gatewayTransactionId, "Giao dịch vẫn đang xử lý.");
        }

        return new PaymentGatewayResult(PaymentGatewayStatus.SUCCEEDED, gatewayTransactionId);
    }
}