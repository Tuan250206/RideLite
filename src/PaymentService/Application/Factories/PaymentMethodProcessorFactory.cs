using PaymentService.Domain.Enums;
using PaymentService.Application.Processors;

namespace PaymentService.Application.Factories;

// Không dùng switch: factory nhận TẤT CẢ processor qua DI,
// thêm phương thức thanh toán mới = thêm 1 class, KHÔNG sửa file này (OCP).
public sealed class PaymentMethodProcessorFactory : IPaymentMethodProcessorFactory
{
    private readonly IEnumerable<IPaymentMethodProcessor> _processors;

    public PaymentMethodProcessorFactory(
        IEnumerable<IPaymentMethodProcessor> processors)
    {
        _processors = processors;
    }

    public IPaymentMethodProcessor Create(PaymentMethod method)
        => _processors.FirstOrDefault(processor => processor.Method == method)
           ?? throw new ArgumentException("Phương thức thanh toán không hợp lệ.");
}