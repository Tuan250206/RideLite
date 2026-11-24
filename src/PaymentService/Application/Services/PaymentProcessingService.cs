using PaymentService.Application.DTOs;
using PaymentService.Application.Events;
using PaymentService.Application.Factories;
using PaymentService.Application.Interfaces;
using PaymentService.Application.Models;
using PaymentService.Domain.Entities;
using PaymentService.Domain.Interfaces;
using PaymentService.Domain.Enums;

namespace PaymentService.Application.Services;

public class PaymentProcessingService : IPaymentService
{
    private readonly IPaymentRepository _paymentRepo;
    private readonly IPaymentAccountRepository _paymentAccountRepo;
    private readonly ILedgerEntryRepository _ledgerRepo;
    private readonly IPaymentGateway _paymentGateway;
    private readonly IPaymentMethodProcessorFactory _processorFactory;

    public PaymentProcessingService(
        IPaymentRepository paymentRepo,
        IPaymentAccountRepository accountRepo,
        ILedgerEntryRepository ledgerRepo,
        IPaymentGateway paymentGateway,
        IPaymentMethodProcessorFactory processorFactory)
    {
        _paymentRepo = paymentRepo;
        _paymentAccountRepo = accountRepo;
        _ledgerRepo = ledgerRepo;
        _paymentGateway = paymentGateway;
        _processorFactory = processorFactory;
    }

    public async Task<PaymentResponseDto> ProcessTripPaymentAsync(PaymentRequestDto request)
    {
        if (request.TripId == Guid.Empty)
        {
            throw new ArgumentException("TripId không hợp lệ.");
        }

        if (request.Amount <= 0)
        {
            throw new ArgumentException("Số tiền chuyến đi phải lớn hơn 0.");
        }

        if (request.TipAmount < 0)
        {
            throw new ArgumentException("Tiền tip không được nhỏ hơn 0.");
        }

        if (request.RiderId == Guid.Empty)
        {
            throw new ArgumentException("RiderId không hợp lệ.");
        }

        if (string.IsNullOrWhiteSpace(request.DriverId))
        {
            throw new ArgumentException("DriverId không hợp lệ.");
        }

        if (string.Equals(
                request.RiderId.ToString(),
                request.DriverId,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Rider và driver không được trùng nhau.");
        }

        var processor = _processorFactory.Create(request.Method); string idempotencyKey = $"TRIP_PAYMENT_{request.TripId}" ; 
        var charge = await processor.ChargeAsync(request, idempotencyKey); 
        if (charge.Status != ChargeStatus.Charged) 
        return new PaymentResponseDto(charge.PaymentId, request.TripId,
            request.Amount + request.TipAmount,
            charge.Status == ChargeStatus.Pending ? "PENDING" : "FAILED" ,
            charge.Message); 

        var payout = await processor.PayoutAsync(charge.PaymentId); 
        return new PaymentResponseDto(charge.PaymentId, request.TripId,
        request.Amount + request.TipAmount, payout.Status, payout.Message);
    }

    public async Task<PaymentResponseDto> RetryPaymentAsync(Guid paymentId)
    {
        var payment = await _paymentRepo.GetByIdAsync(paymentId);

        if (payment == null)
        {
            throw new KeyNotFoundException("Không tìm thấy giao dịch thanh toán.");
        }

        if (payment.PaymentMethod != "CARD")
        {
            throw new InvalidOperationException("Chỉ giao dịch thẻ (CARD) mới cần retry.");
        }

        // Chỉ giao dịch đang PENDING mới cần retry.
        // Nếu đã SUCCESS/FAILED/REFUNDED -> chặn, tránh cộng tiền 2 lần.
        if (payment.Status != "PENDING")
        {
            throw new InvalidOperationException("Chỉ giao dịch đang PENDING mới được retry.");
        }

        const int maxRetryAttempts = 3;
        if (payment.RetryCount >= maxRetryAttempts)
        {
            // Vượt quá 3 lần mà cổng vẫn chưa xác nhận -> Chốt FAILED vĩnh viễn
            await _paymentRepo.UpdateStatusWithEventAsync(
                payment.PaymentId,
                "FAILED",
                PaymentEventFactory.ForFailed(payment, $"Giao dịch thất bại: Đã vượt quá số lần thử lại cho phép ({maxRetryAttempts} lần)."));
            throw new InvalidOperationException($"Giao dịch đã vượt quá số lần retry cho phép ({maxRetryAttempts} lần). Đã chuyển sang FAILED.");
        }
        // Tăng biến đếm và lưu lại
        payment.RetryCount++;
        await _paymentRepo.UpdateStatusAsync(payment.PaymentId, "PENDING"); // hoặc cập nhật RetryCount

        // Giao cho processor của phương thức xử lý: hỏi lại gateway về ĐÚNG giao dịch cũ,
        // không charge lại, không đổi token.
        var processor = _processorFactory.Create(
            Enum.Parse<PaymentMethod>(payment.PaymentMethod));

        return await processor.ResolvePendingAsync(payment);  
    }

    public async Task<PaymentResponseDto> RefundAsync(Guid paymentId)
    {
        var payment = await _paymentRepo.GetByIdAsync(paymentId);

        if (payment == null)
        {
            throw new KeyNotFoundException(
                "Không tìm thấy giao dịch thanh toán.");
        }

        // Idempotency: hoàn tiền là thao tác chỉ được xảy ra MỘT lần, nên gọi lại
        // phải trả về ĐÚNG kết quả cũ thay vì báo lỗi. REFUNDING là trạng thái
        // "đang chạy dở", cũng trả về nguyên trạng chứ không chen vào.
        if (payment.Status is "REFUNDED" or "REFUNDING")
        {
            return BuildRefundResult(payment);
        }

        if (payment.Status != "SUCCESS")
        {
            throw new InvalidOperationException(
                "Chỉ giao dịch SUCCESS mới được hoàn tiền.");
        }

        var ledgerEntries = (
            await _ledgerRepo.GetByPaymentIdAsync(paymentId))
            .Where(entry =>
                entry.Description == null ||
                !entry.Description.StartsWith("Hoàn tiền"))
            .ToList();

        if (ledgerEntries.Count == 0)
        {
            throw new InvalidOperationException(
                "Không tìm thấy ledger của giao dịch.");
        }

        // Kiểm tra tài khoản TRƯỚC khi chiếm chỗ: các bước này chỉ đọc, nên nếu
        // dữ liệu ledger hỏng thì giao dịch vẫn còn SUCCESS và còn retry được.
        await EnsureRefundAccountsExistAsync(payment, ledgerEntries);

        // CHỐT CHỖ NGUYÊN TỬ: chỉ MỘT request đổi được SUCCESS -> REFUNDING.
        // Đây là điểm mấu chốt của toàn bộ thao tác hoàn tiền: một khi đã sang
        // REFUNDING thì không ai vào lại được, kể cả khi request này chết giữa
        // vòng lặp bên dưới. Nhờ vậy không có chuyện hoàn tiền hai lần.
        if (!await _paymentRepo.TryStartRefundAsync(paymentId))
        {
            var current = await _paymentRepo.GetByIdAsync(paymentId);

            if (current == null)
            {
                throw new KeyNotFoundException(
                    "Không tìm thấy giao dịch thanh toán.");
            }

            // Request khác đã chiếm chỗ (hoặc vừa hoàn tiền xong) -> không làm gì thêm.
            return BuildRefundResult(current);
        }

        if (payment.PaymentMethod == "CARD")
        {
            var refundSuccess =
                await _paymentGateway.RefundCardAsync(
                    payment.PaymentId,
                    payment.Amount);

            if (!refundSuccess)
            {
                // Cổng thất bại và chưa có đồng nào bị dịch chuyển trong hệ thống
                // của mình: trả giao dịch về SUCCESS để client còn đường thử lại.
                await _paymentRepo.UpdateStatusAsync(
                    payment.PaymentId,
                    "SUCCESS");

                throw new InvalidOperationException(
                    "Cổng thanh toán thẻ hoàn tiền thất bại.");
            }
        }

        foreach (var entry in ledgerEntries)
        {
            if (payment.PaymentMethod == "CARD")
            {
                var creditedAccount =
                    await _paymentAccountRepo.GetByIdAsync(
                        entry.ToAccountId);

                if (creditedAccount == null)
                {
                    throw new KeyNotFoundException(
                        $"Không tìm thấy tài khoản nhận tiền " +
                        $"{entry.ToAccountId} trong ledger.");
                }

                // Thu hoài tiền từ ví người nhận (nguyên tử: chỉ trừ khi đủ số dư).
                if (!await _paymentAccountRepo.TryDebitAsync(
                        creditedAccount.AccountId, entry.Amount))
                {
                    throw new InvalidOperationException(
                        $"Ví tài khoản nhận tiền {creditedAccount.AccountId} không đủ số dư để hoàn tiền.");
                }
            }
            else
            {
                var fromAccount =
                    await _paymentAccountRepo.GetByIdAsync(entry.FromAccountId);

                var toAccount =
                    await _paymentAccountRepo.GetByIdAsync(entry.ToAccountId);

                if (fromAccount == null || toAccount == null)
                {
                    throw new KeyNotFoundException(
                        $"Không tìm thấy tài khoản trong ledger. " +
                        $"FromAccountId: {entry.FromAccountId}, " +
                        $"ToAccountId: {entry.ToAccountId}");
                }

                await _paymentAccountRepo.CreditAsync(
                    fromAccount.AccountId,
                    entry.Amount);

                if (!await _paymentAccountRepo.TryDebitAsync(
                        toAccount.AccountId, entry.Amount))
                {
                    throw new InvalidOperationException(
                        $"Ví tài khoản nhận tiền {toAccount.AccountId} không đủ số dư để hoàn tiền.");
                }
            }

            await _ledgerRepo.AddLedgerEntryAsync(new LedgerEntries
            {
                EntryId = Guid.NewGuid(),
                PaymentId = payment.PaymentId,
                FromAccountId = entry.ToAccountId,
                ToAccountId = entry.FromAccountId,
                Amount = entry.Amount,
                Description = $"Hoàn tiền cho giao dịch {payment.PaymentId}",
                CreatedAt = DateTime.UtcNow
            });
        }

        // Ghi trạng thái cuối + đẩy event hoàn tiền vào outbox trong CÙNG một lệnh ghi.
        // Nhờ vậy không thể xảy ra chuyện TripService nhận thông báo "đã hoàn tiền"
        // cho một giao dịch mà tiền chưa thực sự được trả lại.
        await _paymentRepo.UpdateStatusWithEventAsync(
            payment.PaymentId,
            "REFUNDED",
            PaymentEventFactory.ForRefunded(payment));

        return new PaymentResponseDto(
            payment.PaymentId,
            payment.TripId,
            payment.Amount,
            "REFUNDED",
            "Hoàn tiền thành công."
        );
    }

    // Trả kết quả hoàn tiền hiện có mà không dịch chuyển thêm đồng nào.
    private static PaymentResponseDto BuildRefundResult(Payments payment) =>
        new(
            payment.PaymentId,
            payment.TripId,
            payment.Amount,
            payment.Status,
            payment.Status == "REFUNDED"
                ? "Giao dịch đã được hoàn tiền trước đó (Idempotent)."
                : "Giao dịch đang được hoàn tiền (Idempotent).");

    // Chỉ ĐỌC: xác nhận mọi tài khoản trong ledger còn tồn tại TRƯỚC khi
    // chuyển giao dịch sang REFUNDING, để lỗi dữ liệu không làm kẹt giao dịch.
    private async Task EnsureRefundAccountsExistAsync(
        Payments payment,
        List<LedgerEntries> ledgerEntries)
    {
        foreach (var entry in ledgerEntries)
        {
            if (payment.PaymentMethod == "CARD")
            {
                var creditedAccount =
                    await _paymentAccountRepo.GetByIdAsync(
                        entry.ToAccountId);

                if (creditedAccount == null)
                {
                    throw new KeyNotFoundException(
                        $"Không tìm thấy tài khoản nhận tiền " +
                        $"{entry.ToAccountId} trong ledger.");
                }
            }
            else
            {
                var fromAccount =
                    await _paymentAccountRepo.GetByIdAsync(
                        entry.FromAccountId);

                var toAccount =
                    await _paymentAccountRepo.GetByIdAsync(
                        entry.ToAccountId);

                if (fromAccount == null || toAccount == null)
                {
                    throw new KeyNotFoundException(
                        $"Không tìm thấy account trong ledger. " +
                        $"From: {entry.FromAccountId}, " +
                        $"To: {entry.ToAccountId}");
                }
            }
        }
    }

    // Trạng thái đã chốt, không thể xử lý lại.
    private static bool IsFinalStatus(string status) =>
        status is "SUCCESS" or "REFUNDED";
}