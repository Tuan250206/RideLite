namespace PaymentService.Application.Interfaces;

public interface IPaymentGateway
{
    Task<bool> ChargeCardAsync(Guid riderId, decimal amount);
}