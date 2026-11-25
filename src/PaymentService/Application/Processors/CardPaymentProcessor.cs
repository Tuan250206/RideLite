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

    public async Task<ChargeOutcome> ChargeAsync(PaymentRequestDto request, string idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(request.PaymentToken))
            throw new ArgumentException("Thanh toán bằng thẻ phải có payment token.");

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

        if (!await _paymentRepo.TryClaimPaymentAsync(claim))
        {
            var existing = await _paymentRepo.GetByIdempotencyKeyAsync(idempotencyKey)
                ?? throw new InvalidOperationException("Không tìm thấy bản ghi thanh toán.");
            if (existing.Status != "FAILED")
                return new ChargeOutcome(existing.PaymentId, ChargeStatus.Charged, "Giao dịch đã được xử lý trước đó (Idempotent).");
            if (!await _paymentRepo.TryReclaimFailedAsync(existing.PaymentId))
                return new ChargeOutcome(existing.PaymentId, ChargeStatus.Pending, "Đang xử lý lại (Idempotent).");
            existing.Status = "PENDING";
            claim = existing;
        }
        
        var gatewayResult = await _paymentGateway.ChargeCardAsync(request.PaymentToken, claim.Amount);

        if (gatewayResult.Status == PaymentGatewayStatus.FAILED)
        {
            await _paymentRepo.UpdateStatusWithEventAsync(claim.PaymentId, "FAILED",
                PaymentEventFactory.ForFailed(claim, "Thanh toán qua thẻ ngân hàng thất bại."),
                gatewayResult.GatewayTransactionId);
            return new ChargeOutcome(claim.PaymentId, ChargeStatus.Failed,
                "Thanh toán qua thẻ ngân hàng thất bại.");
        }

        if (gatewayResult.Status == PaymentGatewayStatus.PENDING)
        {
            await _paymentRepo.UpdateGatewayResultAsync(claim.PaymentId, "PENDING",
                gatewayResult.GatewayTransactionId);
            return new ChargeOutcome(claim.PaymentId, ChargeStatus.Pending,
                "Giao dịch đang được xử lý (PENDING).");
        }

        await _paymentRepo.UpdateGatewayResultAsync(claim.PaymentId, "CHARGED",
            gatewayResult.GatewayTransactionId);

        return new ChargeOutcome(claim.PaymentId, ChargeStatus.Charged, "Đã charge thẻ.");
    }

    // Bước 2 dùng CHUNG logic với ResolvePendingAsync (đã có sẵn hàm private
    // CreditDriverAndPlatformAsync) -> tận dụng lại, đừng viết lại.
    public async Task<PayoutOutcome> PayoutAsync(Guid paymentId)
    {
        var payment = await _paymentRepo.GetByIdAsync(paymentId)
            ?? throw new KeyNotFoundException("Không tìm thấy giao dịch thanh toán.");

        if (payment.Status != "CHARGED")
            throw new InvalidOperationException($"Giao dịch không ở CHARGED (đang {payment.Status}).");

        decimal platformFee        = payment.FareAmount * SystemConstants.PlatformFeeRate;
        decimal driverTripFare     = payment.FareAmount - platformFee;
        decimal driverTotalReceive = driverTripFare + payment.TipAmount;

        await CreditDriverAndPlatformAsync(payment, driverTripFare, driverTotalReceive, platformFee);

        await _paymentRepo.UpdateStatusWithEventAsync(
            paymentId, "SUCCESS", PaymentEventFactory.ForSuccess(payment));

        return new PayoutOutcome(paymentId, "SUCCESS", "Thanh toán qua thẻ thành công.");
    }

    // Bù trừ CARD = gọi lại cổng thẻ để hoàn tiền.
    public async Task CompensateChargeAsync(Guid paymentId)
    {
        var payment = await _paymentRepo.GetByIdAsync(paymentId)
            ?? throw new KeyNotFoundException("Không tìm thấy giao dịch thanh toán.");

        if (payment.Status != "CHARGED") return;

        var ok = await _paymentGateway.RefundCardAsync(payment.PaymentId, payment.Amount);
        if (!ok) throw new InvalidOperationException("Cổng thẻ hoàn tiền thất bại.");

        await _paymentRepo.UpdateStatusWithEventAsync(
            paymentId, "REFUNDED", PaymentEventFactory.ForRefunded(payment));
    }

        // 👉 TRIỂN KHAI ResolvePendingAsync CỦA INTERFACE (Dùng khi retry)
    public async Task<PaymentResponseDto> ResolvePendingAsync(Payments payment)
    {
        if (string.IsNullOrEmpty(payment.GatewayTransactionId))
        {
            throw new InvalidOperationException("Giao dịch thẻ không có mã tham chiếu của cổng thanh toán.");
        }

        var gatewayResult = await _paymentGateway.GetChargeStatusAsync(payment.GatewayTransactionId);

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

        decimal platformFee = payment.FareAmount * SystemConstants.PlatformFeeRate;
        decimal driverTripFare = payment.FareAmount - platformFee;
        decimal driverTotalReceive = driverTripFare + payment.TipAmount;

        await CreditDriverAndPlatformAsync(payment, driverTripFare, driverTotalReceive, platformFee);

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

    // HÀM PHỤ DÙNG CHUNG CHO PayoutAsync VÀ ResolvePendingAsync
    private async Task CreditDriverAndPlatformAsync(
        Payments payment,
        decimal driverTripFare,
        decimal driverTotalReceive,
        decimal platformFee)
    {
        var driverAccount = await _paymentAccountRepo.GetByOwnerIdAsync(payment.DriverId)
            ?? throw new KeyNotFoundException("Không tìm thấy tài khoản ví của tài xế.");

        var systemAccount = await _paymentAccountRepo.GetByOwnerIdAsync(SystemConstants.SystemOwnerId)
            ?? throw new KeyNotFoundException("Không tìm thấy tài khoản ví hệ thống của sàn.");

        await _paymentAccountRepo.CreditAsync(driverAccount.AccountId, driverTotalReceive);
        await _paymentAccountRepo.CreditAsync(systemAccount.AccountId, platformFee);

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