using PaymentService.Application.DTOs;
using PaymentService.Application.Interfaces;
using PaymentService.Application.Models;
using PaymentService.Domain.Entities;
using PaymentService.Domain.Interfaces;
using PaymentService.Domain.Enums;
using PaymentService.Domain.Common;

namespace PaymentService.Application.Services;

public class PaymentProcessingService : IPaymentService
{
    private readonly IPaymentRepository _paymentRepo;
    private readonly IPaymentAccountRepository _paymentAccountRepo;
    private readonly ILedgerEntryRepository _ledgerRepo;
    private readonly IPaymentGateway _paymentGateway;

    private const decimal PLATFORM_FEE_RATE = 0.20m;
    public PaymentProcessingService(
        IPaymentRepository paymentRepo,
        IPaymentAccountRepository accountRepo,
        ILedgerEntryRepository ledgerRepo,
        IPaymentGateway paymentGateway)
    {
        _paymentRepo = paymentRepo;
        _paymentAccountRepo = accountRepo;
        _ledgerRepo = ledgerRepo;
        _paymentGateway = paymentGateway;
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

        if (request.DriverId == Guid.Empty)
        {
            throw new ArgumentException("DriverId không hợp lệ.");
        }

        if (request.RiderId == request.DriverId)
        {
            throw new ArgumentException("Rider và driver không được trùng nhau.");
        }

        string idempotencyKey = $"TRIP_PAYMENT_{request.TripId}";
        // 1. Kiểm tra Idempotency chống trừ tiền 2 lần
        var existingPayment = await _paymentRepo.GetByIdempotencyKeyAsync(idempotencyKey);
        if (existingPayment != null)
        {
            return new PaymentResponseDto(
                existingPayment.PaymentId,
                existingPayment.TripId,
                existingPayment.Amount,
                existingPayment.Status,
                "Giao dịch đã được xử lý trước đó (Idempotent)."
            );
        }

        // 2. Tính toán tiền chia:
        // - Sàn chỉ thu 20% trên cước cuốc xe (Amount)
        // - Tài xế nhận 80% cước cuốc xe + 100% tiền Tip
        decimal platformFee = request.Amount * PLATFORM_FEE_RATE;
        decimal driverTripFare = request.Amount - platformFee;
        decimal driverTotalReceive = driverTripFare + request.TipAmount;

        // 3. Phân luồng thanh toán
        return request.Method switch
        {
            PaymentMethod.WALLET => await ProcessWalletPaymentAsync(request, idempotencyKey, driverTripFare, driverTotalReceive, platformFee),
            PaymentMethod.CARD   => await ProcessCardPaymentAsync(request, idempotencyKey, driverTripFare, driverTotalReceive, platformFee),
            _ => throw new ArgumentException("Phương thức thanh toán không hợp lệ.")
        };
    }

    private async Task<PaymentResponseDto> ProcessWalletPaymentAsync(
        PaymentRequestDto request,
        string idempotencyKey,
        decimal driverTripFare,
        decimal driverTotalReceive,
        decimal platformFee)
    {
        // 1. Lấy thông tin tài khoản ví của Rider và Driver
        var riderAccount = await _paymentAccountRepo.GetByOwnerIdAsync(request.RiderId);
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
            CreatedAt = DateTime.UtcNow
        };

        bool claimed = await _paymentRepo.TryClaimPaymentAsync(claim);

        if (!claimed)
        {
            // Có request khác đã chiếm chỗ -> trả bản ghi hiện có, KHÔNG trừ ví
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

        // 3. Kiểm tra số dư ví khách hàng (phải đủ trả cả cước + tip)
        if (riderAccount.Balance < claim.Amount)
        {
            await _paymentRepo.UpdateStatusAsync(claim.PaymentId, "FAILED");

            return new PaymentResponseDto(
                claim.PaymentId,
                claim.TripId,
                claim.Amount,
                "FAILED",
                "Số dư ví khách hàng không đủ để thanh toán cuốc xe."
            );
        }

        // 4. Cập nhật số dư 3 ví
        await _paymentAccountRepo.UpdateBalanceAsync(
            riderAccount.AccountId, riderAccount.Balance - claim.Amount);
        await _paymentAccountRepo.UpdateBalanceAsync(
            driverAccount.AccountId, driverAccount.Balance + driverTotalReceive);
        await _paymentAccountRepo.UpdateBalanceAsync(
            systemAccount.AccountId, systemAccount.Balance + platformFee);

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

        // 6. Xong xuôi mới đánh dấu SUCCESS
        await _paymentRepo.UpdateStatusAsync(claim.PaymentId, "SUCCESS");

        return new PaymentResponseDto(
            claim.PaymentId,
            claim.TripId,
            claim.Amount,
            "SUCCESS",
            "Thanh toán qua ví thành công."
        );
    }

    private async Task<PaymentResponseDto> ProcessCardPaymentAsync(
        PaymentRequestDto request,
        string idempotencyKey,
        decimal driverTripFare,
        decimal driverTotalReceive,
        decimal platformFee)
    {
        if (string.IsNullOrWhiteSpace(request.PaymentToken))
        {
            throw new ArgumentException(
                "Thanh toán bằng thẻ phải có payment token.");
        }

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
            CreatedAt = DateTime.UtcNow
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
            await _paymentRepo.UpdateGatewayResultAsync(
                claim.PaymentId,
                "FAILED",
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
        await CreditDriverAndPlatformForCardAsync(
            claim,
            driverTripFare,
            driverTotalReceive,
            platformFee);

        await _paymentRepo.UpdateGatewayResultAsync(
            claim.PaymentId,
            "SUCCESS",
            gatewayResult.GatewayTransactionId);

        return new PaymentResponseDto(
            claim.PaymentId,
            claim.TripId,
            claim.Amount,
            "SUCCESS",
            "Thanh toán qua thẻ thành công."
        );
    }

    // Dùng chung cho luồng thanh toán thẻ thành công ban đầu VÀ luồng retry:
    // cộng tiền vào ví tài xế/sàn + ghi sổ cái.
    private async Task CreditDriverAndPlatformForCardAsync(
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

        // Cộng tiền vào ví tài xế và sàn
        await _paymentAccountRepo.UpdateBalanceAsync(driverAccount.AccountId, driverAccount.Balance + driverTotalReceive);
        await _paymentAccountRepo.UpdateBalanceAsync(systemAccount.AccountId, systemAccount.Balance + platformFee);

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

        if (string.IsNullOrEmpty(payment.GatewayTransactionId))
        {
            throw new InvalidOperationException(
                "Giao dịch thiếu mã tham chiếu của cổng thanh toán.");
        }

        // Hỏi lại gateway về ĐÚNG giao dịch cũ.
        // Không charge lại, không đổi token.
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
            await _paymentRepo.UpdateStatusAsync(payment.PaymentId, "FAILED");

            return new PaymentResponseDto(
                payment.PaymentId,
                payment.TripId,
                payment.Amount,
                "FAILED",
                "Giao dịch thất bại sau khi retry."
            );
        }

        // 3. Thành công -> giờ mới chia tiền + ghi ledger + chuyển SUCCESS
        decimal platformFee = payment.FareAmount * PLATFORM_FEE_RATE;
        decimal driverTripFare = payment.FareAmount - platformFee;
        decimal driverTotalReceive = driverTripFare + payment.TipAmount;

        await CreditDriverAndPlatformForCardAsync(
            payment,
            driverTripFare,
            driverTotalReceive,
            platformFee);

        await _paymentRepo.UpdateStatusAsync(payment.PaymentId, "SUCCESS");

        return new PaymentResponseDto(
            payment.PaymentId,
            payment.TripId,
            payment.Amount,
            "SUCCESS",
            "Retry thành công, đã thanh toán qua thẻ."
        );
    }

    public async Task<PaymentResponseDto> RefundAsync(Guid paymentId)
    {
        var payment = await _paymentRepo.GetByIdAsync(paymentId);

        if (payment == null)
        {
            throw new KeyNotFoundException(
                "Không tìm thấy giao dịch thanh toán.");
        }

        if (payment.Status == "REFUNDED")
        {
            throw new InvalidOperationException(
                "Giao dịch này đã được hoàn tiền trước đó.");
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

        if (payment.PaymentMethod == "CARD")
        {
            var refundSuccess =
                await _paymentGateway.RefundCardAsync(
                    payment.PaymentId,
                    payment.Amount);

            if (!refundSuccess)
            {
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

                await _paymentAccountRepo.UpdateBalanceAsync(
                    creditedAccount.AccountId,
                    creditedAccount.Balance - entry.Amount);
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

                await _paymentAccountRepo.UpdateBalanceAsync(
                    fromAccount.AccountId,
                    fromAccount.Balance + entry.Amount);

                await _paymentAccountRepo.UpdateBalanceAsync(
                    toAccount.AccountId,
                    toAccount.Balance - entry.Amount);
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

        await _paymentRepo.UpdateStatusAsync(
            payment.PaymentId,
            "REFUNDED");

        return new PaymentResponseDto(
            payment.PaymentId,
            payment.TripId,
            payment.Amount,
            "REFUNDED",
            "Hoàn tiền thành công."
        );
    }
}