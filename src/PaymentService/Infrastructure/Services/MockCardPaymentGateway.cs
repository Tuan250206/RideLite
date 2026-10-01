using PaymentService.Application.Interfaces;

namespace PaymentService.Infrastructure.Services;

public class MockCardPaymentGateway : IPaymentGateway
{
    public async Task<bool> ChargeCardAsync(Guid riderId, decimal amount)
    {
        // Chờ 0.5s giả vờ như đang gửi tín hiệu qua internet tới ngân hàng
        await Task.Delay(500);

        // Nếu số tiền cuốc xe trên 50 triệu: Giả vờ thẻ hết hạn mức -> Thất bại
        if (amount > 50_000_000) 
            return false;

        // Dưới 50 triệu: Giả vờ trừ tiền thẻ thành công
        return true;
    }
}