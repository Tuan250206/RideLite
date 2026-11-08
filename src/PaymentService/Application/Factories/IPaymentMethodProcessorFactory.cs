using PaymentService.Domain.Enums;
using PaymentService.Application.Processors;

namespace PaymentService.Application.Factories;

public interface IPaymentMethodProcessorFactory
{
    IPaymentMethodProcessor Create(PaymentMethod method);
}