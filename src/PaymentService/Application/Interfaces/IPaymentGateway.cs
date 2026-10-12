namespace PaymentService.Application.Interfaces;

public interface IPaymentGateway
{
    Task<bool> ChargeCardAsync(string paymentToken, decimal amount);
    Task<bool> RefundCardAsync(Guid paymentId, decimal amount);
}