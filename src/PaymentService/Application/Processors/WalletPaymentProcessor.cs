using PaymentService.Application.DTOs;
using PaymentService.Application.Events;
using PaymentService.Domain.Common;
using PaymentService.Domain.Entities;
using PaymentService.Domain.Enums;
using PaymentService.Domain.Interfaces;

namespace PaymentService.Application.Processors;

public sealed class WalletPaymentProcessor : IPaymentMethodProcessor
{
    private readonly IPaymentRepository _paymentRepo;
    private readonly IPaymentAccountRepository _paymentAccountRepo;
    private readonly ILedgerEntryRepository _ledgerRepo;

    public WalletPaymentProcessor(
        IPaymentRepository paymentRepo,
        IPaymentAccountRepository paymentAccountRepo,
        ILedgerEntryRepository ledgerRepo)
    {
        _paymentRepo = paymentRepo;
        _paymentAccountRepo = paymentAccountRepo;
        _ledgerRepo = ledgerRepo;
    }

    public PaymentMethod Method => PaymentMethod.WALLET;

    public async Task<PaymentResponseDto> ProcessAsync(
        PaymentRequestDto request,
        string idempotencyKey)
    {
        // Tính tiền chia:
        // - Sàn chỉ thu 20% trên cước cuốc xe (Amount)
        // - Tài xế nhận 80% cước cuốc xe + 100% tiền Tip
        decimal platformFee = request.Amount * SystemConstants.PlatformFeeRate;
        decimal driverTripFare = request.Amount - platformFee;
        decimal driverTotalReceive = driverTripFare + request.TipAmount;

        // 1. Lấy thông tin tài khoản ví của Rider và Driver
        //    RiderId là GUID nên phải chuyển về chuỗi cho khớp kiểu khóa ngoại
        //    của OwnerId; DriverId đã là chuỗi tự do từ MatchingService.
        var riderAccount = await _paymentAccountRepo.GetByOwnerIdAsync(request.RiderId.ToString());
        if (riderAccount == null)
            throw new KeyNotFoundException("Không tìm thấy tài khoản ví của khách hàng.");

        var driverAccount = await _paymentAccountRepo.GetByOwnerIdAsync(request.DriverId);
        if (driverAccount == null)
            throw new KeyNotFoundException("Không tìm thấy tài khoản ví của tài xế.");

        var systemAccount = await _paymentAccountRepo.GetByOwnerIdAsync(SystemConstants.SystemOwnerId);
        if (systemAccount == null)
            throw new KeyNotFoundException("Không tìm thấy tài khoản ví hệ thống của sàn.");

        // 2. Chiếm chỗ trước: tạo bản ghi PENDING giữ IdempotencyKey.
        //    Chỉ request nào chiếm được mới có quyền trừ tiền ví.
        var claim = new Payments
        {
            PaymentId = Guid.NewGuid(),
            TripId = request.TripId,
            DriverId = request.DriverId,
            FareAmount = request.Amount,
            TipAmount = request.TipAmount,
            Amount = request.Amount + request.TipAmount,
            PaymentMethod = "WALLET",
            Status = "PENDING",
            IdempotencyKey = idempotencyKey,
            CreatedAt = DateTime.UtcNow,
            RiderId = request.RiderId,
            UpdatedAt = null,
            PendingEvents = new()
        };

        bool claimed = await _paymentRepo.TryClaimPaymentAsync(claim);

        if (!claimed)
        {
            // Đã có bản ghi cùng IdempotencyKey -> KHÔNG trừ ví thêm lần nữa.
            var existing = await _paymentRepo.GetByIdempotencyKeyAsync(idempotencyKey);

            if (existing == null)
            {
                throw new InvalidOperationException(
                    "Không chiếm được giao dịch nhưng cũng không tìm thấy bản ghi.");
            }

            // Đã có kết quả cuối cùng, hoặc đang xử lý dở -> trả nguyên trạng.
            if (existing.Status != "FAILED")
            {
                return new PaymentResponseDto(
                    existing.PaymentId,
                    existing.TripId,
                    existing.Amount,
                    existing.Status,
                    "Giao dịch đã được xử lý trước đó (Idempotent)."
                );
            }

            // Lần trước thất bại (ví dụ thiếu tiền) -> cho phép thử lại trên CHÍNH
            // bản ghi cũ để giữ nguyên PaymentId và lịch sử giao dịch.
            // FAILED -> PENDING là thao tác nguyên tử: chỉ một request thắng.
            if (!await _paymentRepo.TryReclaimFailedAsync(existing.PaymentId))
            {
                return new PaymentResponseDto(
                    existing.PaymentId,
                    existing.TripId,
                    existing.Amount,
                    "PENDING",
                    "Giao dịch đang được xử lý lại (Idempotent)."
                );
            }

            existing.Status = "PENDING";
            existing.FareAmount = request.Amount;
            existing.TipAmount = request.TipAmount;
            existing.Amount = request.Amount + request.TipAmount;

            claim = existing;
        }

        // 3. Trừ tiền ví khách: điều kiện "số dư >= số tiền" nằm NGAY TRONG filter
        //    của lệnh ghi, nên kiểm tra và trừ tiền là MỘT thao tác nguyên tử trên
        //    server. Nhờ vậy hai request song song không thể cùng tiêu một khoản tiền.
        if (!await _paymentAccountRepo.TryDebitAsync(
                riderAccount.AccountId, claim.Amount))
        {
            // Đổi trạng thái + ghi event vào outbox trong CÙNG một lệnh ghi.
            await _paymentRepo.UpdateStatusWithEventAsync(
                claim.PaymentId,
                "FAILED",
                PaymentEventFactory.ForFailed(claim, "Số dư ví khách hàng không đủ để thanh toán cuốc xe."));

            return new PaymentResponseDto(
                claim.PaymentId,
                claim.TripId,
                claim.Amount,
                "FAILED",
                "Số dư ví khách hàng không đủ để thanh toán cuốc xe."
            );
        }

        // 4. Cộng tiền ví tài xế và sàn bằng $inc: không đọc số dư trước nên
        //    không ghi đè mất tiền các giao dịch song song vừa cộng vào.
        await _paymentAccountRepo.CreditAsync(
            driverAccount.AccountId, driverTotalReceive);
        await _paymentAccountRepo.CreditAsync(
            systemAccount.AccountId, platformFee);

        // 5. Ghi sổ cái:
        // 1. Cước xe cho tài xế (80%)
        await _ledgerRepo.AddLedgerEntryAsync(new LedgerEntries
        {
            EntryId = Guid.NewGuid(),
            PaymentId = claim.PaymentId,
            FromAccountId = riderAccount.AccountId,
            ToAccountId = driverAccount.AccountId,
            Amount = driverTripFare,
            Description = $"Thanh toán cước cuốc xe {request.TripId} cho tài xế (80%)",
            CreatedAt = DateTime.UtcNow
        });

        // 2. Tiền Tip cho tài xế (100% - nếu có)
        if (request.TipAmount > 0)
        {
            await _ledgerRepo.AddLedgerEntryAsync(new LedgerEntries
            {
                EntryId = Guid.NewGuid(),
                PaymentId = claim.PaymentId,
                FromAccountId = riderAccount.AccountId,
                ToAccountId = driverAccount.AccountId,
                Amount = request.TipAmount,
                Description = $"Tiền boa (Tip) cuốc xe {request.TripId} cho tài xế",
                CreatedAt = DateTime.UtcNow
            });
        }

        // 3. Phí nền tảng thu về sàn (20%)
        await _ledgerRepo.AddLedgerEntryAsync(new LedgerEntries
        {
            EntryId = Guid.NewGuid(),
            PaymentId = claim.PaymentId,
            FromAccountId = riderAccount.AccountId,
            ToAccountId = systemAccount.AccountId,
            Amount = platformFee,
            Description = $"Phí nền tảng cuốc xe {request.TripId} (20%)",
            CreatedAt = DateTime.UtcNow
        });

        // 6. Xong xuôi mới đánh dấu SUCCESS kèm event vào outbox (cùng một lệnh ghi)
        await _paymentRepo.UpdateStatusWithEventAsync(
            claim.PaymentId,
            "SUCCESS",
            PaymentEventFactory.ForSuccess(claim));

        return new PaymentResponseDto(
            claim.PaymentId,
            claim.TripId,
            claim.Amount,
            "SUCCESS",
            "Thanh toán qua ví thành công."
        );
    }

    public Task<PaymentResponseDto> ResolvePendingAsync(Payments payment)
        => throw new InvalidOperationException(
            "Thanh toán bằng ví không có trạng thái PENDING để xử lý lại.");
}