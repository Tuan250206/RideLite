using PaymentService.Application.DTOs;
using PaymentService.Application.Events;
using PaymentService.Application.Models;
using PaymentService.Domain.Common;
using PaymentService.Domain.Entities;
using PaymentService.Domain.Enums;
using PaymentService.Domain.Interfaces;
using PaymentService.Application.Interfaces;

namespace PaymentService.Application.Processors;

public sealed class CardPaymentProcessor : IPaymentMethodProcessor
{
    private readonly IPaymentRepository _paymentRepo;
    private readonly IPaymentAccountRepository _paymentAccountRepo;
    private readonly ILedgerEntryRepository _ledgerRepo;
    private readonly IPaymentGateway _paymentGateway;

    public CardPaymentProcessor(
        IPaymentRepository paymentRepo,
        IPaymentAccountRepository paymentAccountRepo,
        ILedgerEntryRepository ledgerRepo,
        IPaymentGateway paymentGateway)
    {
        _paymentRepo = paymentRepo;
        _paymentAccountRepo = paymentAccountRepo;
        _ledgerRepo = ledgerRepo;
        _paymentGateway = paymentGateway;
    }

    public PaymentMethod Method => PaymentMethod.CARD;

    public async Task<PaymentResponseDto> ProcessAsync(
        PaymentRequestDto request,
        string idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(request.PaymentToken))
        {
            throw new ArgumentException(
                "Thanh toán bằng thẻ phải có payment token.");
        }

        decimal platformFee = request.Amount * SystemConstants.PlatformFeeRate;
        decimal driverTripFare = request.Amount - platformFee;
        decimal driverTotalReceive = driverTripFare + request.TipAmount;

        // 1. Chiếm chỗ trước: tạo bản ghi PENDING giữ IdempotencyKey.
        //    Chỉ request nào chiếm được mới có quyền gọi cổng thanh toán.
        var claim = new Payments
        {
            PaymentId = Guid.NewGuid(),
            TripId = request.TripId,
            DriverId = request.DriverId,
            FareAmount = request.Amount,
            TipAmount = request.TipAmount,
            Amount = request.Amount + request.TipAmount,
            PaymentMethod = "CARD",
            Status = "PENDING",
            GatewayTransactionId = null,
            IdempotencyKey = idempotencyKey,
            CreatedAt = DateTime.UtcNow,
            RiderId = request.RiderId,
            UpdatedAt = null,
            PendingEvents = new()
        };

        bool claimed = await _paymentRepo.TryClaimPaymentAsync(claim);

        if (!claimed)
        {
            // Có request khác đã chiếm chỗ -> trả bản ghi hiện có, KHÔNG gọi cổng thanh toán
            var existing = await _paymentRepo.GetByIdempotencyKeyAsync(idempotencyKey);

            if (existing == null)
            {
                throw new InvalidOperationException(
                    "Không chiếm được giao dịch nhưng cũng không tìm thấy bản ghi.");
            }

            return new PaymentResponseDto(
                existing.PaymentId,
                existing.TripId,
                existing.Amount,
                existing.Status,
                "Giao dịch đã được xử lý trước đó (Idempotent)."
            );
        }

        // 2. Đã chiếm được chỗ -> giờ mới gọi cổng thanh toán
        var gatewayResult = await _paymentGateway.ChargeCardAsync(
            request.PaymentToken,
            claim.Amount);

        // 2a. Thất bại -> cập nhật FAILED, KHÔNG cộng tiền, KHÔNG ghi ledger
        if (gatewayResult.Status == PaymentGatewayStatus.FAILED)
        {
            // Đổi trạng thái + ghi event vào outbox trong CÙNG một lệnh ghi.
            await _paymentRepo.UpdateStatusWithEventAsync(
                claim.PaymentId,
                "FAILED",
                PaymentEventFactory.ForFailed(claim, "Thanh toán qua thẻ ngân hàng thất bại."),
                gatewayResult.GatewayTransactionId);

            return new PaymentResponseDto(
                claim.PaymentId,
                claim.TripId,
                claim.Amount,
                "FAILED",
                "Thanh toán qua thẻ ngân hàng thất bại."
            );
        }

        // 2b. Đang xử lý -> cập nhật PENDING kèm mã giao dịch, KHÔNG cộng tiền
        if (gatewayResult.Status == PaymentGatewayStatus.PENDING)
        {
            await _paymentRepo.UpdateGatewayResultAsync(
                claim.PaymentId,
                "PENDING",
                gatewayResult.GatewayTransactionId);

            return new PaymentResponseDto(
                claim.PaymentId,
                claim.TripId,
                claim.Amount,
                "PENDING",
                "Giao dịch đang được xử lý (PENDING). Vui lòng xác nhận lại sau."
            );
        }

        // 2c. Thành công -> chia tiền + ghi sổ cái, rồi cập nhật SUCCESS
        await CreditDriverAndPlatformAsync(
            claim,
            driverTripFare,
            driverTotalReceive,
            platformFee);

        await _paymentRepo.UpdateStatusWithEventAsync(
            claim.PaymentId,
            "SUCCESS",
            PaymentEventFactory.ForSuccess(claim),
            gatewayResult.GatewayTransactionId);

        return new PaymentResponseDto(
            claim.PaymentId,
            claim.TripId,
            claim.Amount,
            "SUCCESS",
            "Thanh toán qua thẻ thành công."
        );
    }

    // Xử lý lại giao dịch đang PENDING: hỏi lại gateway về ĐÚNG giao dịch cũ,
    // không charge lại, không đổi token.
    public async Task<PaymentResponseDto> ResolvePendingAsync(Payments payment)
    {
        if (string.IsNullOrEmpty(payment.GatewayTransactionId))
        {
            throw new InvalidOperationException(
                "Giao dịch thiếu mã tham chiếu của cổng thanh toán.");
        }

        var gatewayResult = await _paymentGateway.GetChargeStatusAsync(
            payment.GatewayTransactionId);

        // 1. Vẫn đang xử lý -> giữ nguyên PENDING, chưa chia tiền
        if (gatewayResult.Status == PaymentGatewayStatus.PENDING)
        {
            return new PaymentResponseDto(
                payment.PaymentId,
                payment.TripId,
                payment.Amount,
                payment.Status,
                "Giao dịch vẫn đang xử lý (PENDING). Vui lòng thử lại sau."
            );
        }

        // 2. Thất bại -> chuyển FAILED, không chia tiền, không ghi ledger
        if (gatewayResult.Status == PaymentGatewayStatus.FAILED)
        {
            await _paymentRepo.UpdateStatusWithEventAsync(
                payment.PaymentId,
                "FAILED",
                PaymentEventFactory.ForFailed(payment, "Giao dịch thất bại sau khi retry."));

            return new PaymentResponseDto(
                payment.PaymentId,
                payment.TripId,
                payment.Amount,
                "FAILED",
                "Giao dịch thất bại sau khi retry."
            );
        }

        // 3. Thành công -> giờ mới chia tiền + ghi ledger + chuyển SUCCESS
        decimal platformFee = payment.FareAmount * SystemConstants.PlatformFeeRate;
        decimal driverTripFare = payment.FareAmount - platformFee;
        decimal driverTotalReceive = driverTripFare + payment.TipAmount;

        await CreditDriverAndPlatformAsync(
            payment,
            driverTripFare,
            driverTotalReceive,
            platformFee);

        await _paymentRepo.UpdateStatusWithEventAsync(
            payment.PaymentId,
            "SUCCESS",
            PaymentEventFactory.ForSuccess(payment));

        return new PaymentResponseDto(
            payment.PaymentId,
            payment.TripId,
            payment.Amount,
            "SUCCESS",
            "Giao dịch đã được xử lý thành công sau khi retry."
        );
    }

    // Dùng chung cho luồng thanh toán thẻ thành công ban đầu VÀ luồng retry:
    // cộng tiền vào ví tài xế/sàn + ghi sổ cái.
    private async Task CreditDriverAndPlatformAsync(
        Payments payment,
        decimal driverTripFare,
        decimal driverTotalReceive,
        decimal platformFee)
    {
        var driverAccount = await _paymentAccountRepo.GetByOwnerIdAsync(payment.DriverId);
        if (driverAccount == null)
            throw new KeyNotFoundException("Không tìm thấy tài khoản ví của tài xế.");

        var systemAccount = await _paymentAccountRepo.GetByOwnerIdAsync(SystemConstants.SystemOwnerId);
        if (systemAccount == null)
            throw new KeyNotFoundException("Không tìm thấy tài khoản ví hệ thống của sàn.");

        // Cộng tiền vào ví tài xế và sàn bằng $inc: không đọc số dư trước nên
        // nhiều giao dịch đồng thời không ghi đè lên nhau.
        await _paymentAccountRepo.CreditAsync(driverAccount.AccountId, driverTotalReceive);
        await _paymentAccountRepo.CreditAsync(systemAccount.AccountId, platformFee);

        // Ghi sổ cái:
        // 1. Cước xe vào ví tài xế (80%)
        await _ledgerRepo.AddLedgerEntryAsync(new LedgerEntries
        {
            EntryId = Guid.NewGuid(),
            PaymentId = payment.PaymentId,
            FromAccountId = SystemConstants.CardGatewayAccountId,
            ToAccountId = driverAccount.AccountId,
            Amount = driverTripFare,
            Description = $"Thanh toán thẻ cuốc xe {payment.TripId} vào ví tài xế (80%)",
            CreatedAt = DateTime.UtcNow
        });

        // 2. Tiền Tip vào ví tài xế (nếu có)
        if (payment.TipAmount > 0)
        {
            await _ledgerRepo.AddLedgerEntryAsync(new LedgerEntries
            {
                EntryId = Guid.NewGuid(),
                PaymentId = payment.PaymentId,
                FromAccountId = SystemConstants.CardGatewayAccountId,
                ToAccountId = driverAccount.AccountId,
                Amount = payment.TipAmount,
                Description = $"Tiền boa (Tip) thẻ cuốc xe {payment.TripId} vào ví tài xế",
                CreatedAt = DateTime.UtcNow
            });
        }

        // 3. Phí sàn thu về ví sàn (20%)
        await _ledgerRepo.AddLedgerEntryAsync(new LedgerEntries
        {
            EntryId = Guid.NewGuid(),
            PaymentId = payment.PaymentId,
            FromAccountId = SystemConstants.CardGatewayAccountId,
            ToAccountId = systemAccount.AccountId,
            Amount = platformFee,
            Description = $"Phí nền tảng cuốc xe {payment.TripId} qua thẻ (20%)",
            CreatedAt = DateTime.UtcNow
        });
    }
}