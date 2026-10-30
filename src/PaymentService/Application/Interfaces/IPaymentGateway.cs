using PaymentService.Application.Models;

namespace PaymentService.Application.Interfaces;

public interface IPaymentGateway
{
    Task<PaymentGatewayResult> ChargeCardAsync(string paymentToken, decimal amount);
    Task<bool> RefundCardAsync(Guid paymentId, decimal amount);
    //Dùng để hỏi trạng thái của một giao dịch đã có mã ID tham chiếu
    Task<PaymentGatewayResult> GetChargeStatusAsync(string gatewayTransactionId);
}