using PaymentService.Application.DTOs;
using PaymentService.Application.Events;
using PaymentService.Application.Models;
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

    public async Task<ChargeOutcome> ChargeAsync(
        PaymentRequestDto request, string idempotencyKey)
    {
        var riderAccount = await _paymentAccountRepo
            .GetByOwnerIdAsync(request.RiderId.ToString());
        if (riderAccount == null)
            throw new KeyNotFoundException("Không tìm thấy tài khoản ví của khách hàng.");

        var claim = new Payments { 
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

        if (!await _paymentRepo.TryClaimPaymentAsync(claim))
        {
            var existing = await _paymentRepo.GetByIdempotencyKeyAsync(idempotencyKey)
                ?? throw new InvalidOperationException("Không tìm thấy bản ghi.");

            if (existing.Status != "FAILED")
                return new ChargeOutcome(existing.PaymentId,
                    ChargeStatus.Charged, "Giao dịch đã được xử lý trước đó (Idempotent).");

            if (!await _paymentRepo.TryReclaimFailedAsync(existing.PaymentId))
                return new ChargeOutcome(existing.PaymentId,
                    ChargeStatus.Pending, "Đang xử lý lại (Idempotent).");

            existing.Status = "PENDING";
            existing.FareAmount = request.Amount;
            existing.TipAmount   = request.TipAmount;
            existing.Amount      = request.Amount + request.TipAmount;
            claim = existing;
        }

        // ---- TRỪ VÍ RIDER ----
        if (!await _paymentAccountRepo.TryDebitAsync(riderAccount.AccountId, claim.Amount))
        {
            await _paymentRepo.UpdateStatusWithEventAsync(claim.PaymentId, "FAILED",
                PaymentEventFactory.ForFailed(claim, "Số dư ví khách hàng không đủ để thanh toán cuốc xe."));

            return new ChargeOutcome(claim.PaymentId,
                ChargeStatus.Failed, "Số dư ví khách hàng không đủ để thanh toán cuốc xe.");
        }

        // Tiền ĐÃ rời ví rider. Đóng dấu mốc trung gian (KHÔNG phát event).
        await _paymentRepo.UpdateStatusAsync(claim.PaymentId, "CHARGED");

        return new ChargeOutcome(claim.PaymentId, ChargeStatus.Charged, "Đã trừ tiền ví khách.");
    }

    public async Task<PayoutOutcome> PayoutAsync(Guid paymentId)
    {
        var payment = await _paymentRepo.GetByIdAsync(paymentId)
            ?? throw new KeyNotFoundException("Không tìm thấy giao dịch thanh toán.");

        if (payment.Status != "CHARGED")
            throw new InvalidOperationException(
                $"Giao dịch không ở trạng thái CHARGED (đang {payment.Status}).");

        var riderAccount = await _paymentAccountRepo.GetByOwnerIdAsync(payment.RiderId.ToString())
            ?? throw new KeyNotFoundException("Không tìm thấy tài khoản ví của khách hàng.");
        var driverAccount = await _paymentAccountRepo.GetByOwnerIdAsync(payment.DriverId)
            ?? throw new KeyNotFoundException("Không tìm thấy tài khoản ví của tài xế.");
        var systemAccount = await _paymentAccountRepo.GetByOwnerIdAsync(SystemConstants.SystemOwnerId)
            ?? throw new KeyNotFoundException("Không tìm thấy tài khoản ví hệ thống của sàn.");

        decimal platformFee        = payment.FareAmount * SystemConstants.PlatformFeeRate;
        decimal driverTripFare     = payment.FareAmount - platformFee;
        decimal driverTotalReceive = driverTripFare + payment.TipAmount;

        await _paymentAccountRepo.CreditAsync(driverAccount.AccountId, driverTotalReceive);
        await _paymentAccountRepo.CreditAsync(systemAccount.AccountId, platformFee);

        // 1. Cước xe cho tài xế (80%)
        await _ledgerRepo.AddLedgerEntryAsync(new LedgerEntries
        {
            EntryId = Guid.NewGuid(),
            PaymentId = payment.PaymentId,
            FromAccountId = riderAccount.AccountId,
            ToAccountId = driverAccount.AccountId,
            Amount = driverTripFare,
            Description = $"Thanh toán cước cuốc xe {payment.TripId} cho tài xế (80%)",
            CreatedAt = DateTime.UtcNow
        });

        // 2. Tiền Tip cho tài xế (100% - nếu có)
        if (payment.TipAmount > 0)
        {
            await _ledgerRepo.AddLedgerEntryAsync(new LedgerEntries
            {
                EntryId = Guid.NewGuid(),
                PaymentId = payment.PaymentId,
                FromAccountId = riderAccount.AccountId,
                ToAccountId = driverAccount.AccountId,
                Amount = payment.TipAmount,
                Description = $"Tiền boa (Tip) cuốc xe {payment.TripId} cho tài xế",
                CreatedAt = DateTime.UtcNow
            });
        }

        // 3. Phí nền tảng thu về sàn (20%)
        await _ledgerRepo.AddLedgerEntryAsync(new LedgerEntries
        {
            EntryId = Guid.NewGuid(),
            PaymentId = payment.PaymentId,
            FromAccountId = riderAccount.AccountId,
            ToAccountId = systemAccount.AccountId,
            Amount = platformFee,
            Description = $"Phí nền tảng cuốc xe {payment.TripId} (20%)",
            CreatedAt = DateTime.UtcNow
        });

        await _paymentRepo.UpdateStatusWithEventAsync(
            paymentId, "SUCCESS", PaymentEventFactory.ForSuccess(payment));

        return new PayoutOutcome(paymentId, "SUCCESS", "Thanh toán qua ví thành công.");
    }

    public async Task CompensateChargeAsync(Guid paymentId)
    {
        var payment = await _paymentRepo.GetByIdAsync(paymentId)
            ?? throw new KeyNotFoundException("Không tìm thấy giao dịch thanh toán.");

        if (payment.Status != "CHARGED") return;

        var riderAccount = await _paymentAccountRepo.GetByOwnerIdAsync(payment.RiderId.ToString())
            ?? throw new KeyNotFoundException("Không tìm thấy tài khoản ví của khách hàng.");

        await _paymentAccountRepo.CreditAsync(riderAccount.AccountId, payment.Amount);

        await _ledgerRepo.AddLedgerEntryAsync(new LedgerEntries
        {
            EntryId = Guid.NewGuid(),
            PaymentId = payment.PaymentId,
            FromAccountId = SystemConstants.SystemAccountId, 
            ToAccountId = riderAccount.AccountId,        
            Amount = payment.Amount,
            Description = $"Bù trừ Saga: Hoàn tiền cuốc xe {payment.TripId} do phân bổ Payout thất bại",
            CreatedAt = DateTime.UtcNow
        });

        await _paymentRepo.UpdateStatusWithEventAsync(
            paymentId, "REFUNDED", PaymentEventFactory.ForRefunded(payment));
    }

    // Ví WALLET không đi qua cổng thẻ bên ngoài nên không có trạng thái PENDING cần resolve.
    public Task<PaymentResponseDto> ResolvePendingAsync(Payments payment)
        => throw new NotSupportedException("Phương thức WALLET không có giao dịch PENDING từ cổng thanh toán.");
}