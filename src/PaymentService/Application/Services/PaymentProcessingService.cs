using PaymentService.Application.DTOs;
using PaymentService.Application.Interfaces;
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

        // Kiểm tra số dư ví khách hàng (phải đủ trả cả cước + tip)
        if (riderAccount.Balance < request.Amount + request.TipAmount)
        {
            var failedPayment = new Payments
            {
                PaymentId = Guid.NewGuid(),
                TripId = request.TripId,
                Amount = request.Amount + request.TipAmount,
                PaymentMethod = "WALLET",  
                Status = "FAILED",
                IdempotencyKey = idempotencyKey,
                CreatedAt = DateTime.UtcNow
            };
            await _paymentRepo.AddPaymentAsync(failedPayment);

            return new PaymentResponseDto(
                failedPayment.PaymentId,
                failedPayment.TripId,
                failedPayment.Amount,
                failedPayment.Status,
                "Số dư ví khách hàng không đủ để thanh toán cuốc xe."
            );
        }

        // Cập nhật số dư 3 ví
        await _paymentAccountRepo.UpdateBalanceAsync(riderAccount.AccountId, riderAccount.Balance - (request.Amount + request.TipAmount));
        await _paymentAccountRepo.UpdateBalanceAsync(driverAccount.AccountId, driverAccount.Balance + driverTotalReceive);
        await _paymentAccountRepo.UpdateBalanceAsync(systemAccount.AccountId, systemAccount.Balance + platformFee);

        // 4. Lưu lịch sử thanh toán thành công
        var successPayment = new Payments
        {
            PaymentId = Guid.NewGuid(),
            TripId = request.TripId,
            Amount = request.Amount + request.TipAmount,
            PaymentMethod = "WALLET",
            Status = "SUCCESS",
            IdempotencyKey = idempotencyKey,
            CreatedAt = DateTime.UtcNow
        };
        await _paymentRepo.AddPaymentAsync(successPayment);

        // Ghi sổ cái:
        // 1. Cước xe cho tài xế (80%)
        await _ledgerRepo.AddLedgerEntryAsync(new LedgerEntries
        {
            EntryId = Guid.NewGuid(),
            PaymentId = successPayment.PaymentId,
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
                PaymentId = successPayment.PaymentId,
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
            PaymentId = successPayment.PaymentId,
            FromAccountId = riderAccount.AccountId,
            ToAccountId = systemAccount.AccountId,
            Amount = platformFee,
            Description = $"Phí nền tảng cuốc xe {request.TripId} (20%)",
            CreatedAt = DateTime.UtcNow
        });

        return new PaymentResponseDto(
            successPayment.PaymentId,
            successPayment.TripId,
            successPayment.Amount,
            successPayment.Status,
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

       // 1. Lấy thông tin ví tài xế để cộng tiền
        var driverAccount = await _paymentAccountRepo.GetByOwnerIdAsync(request.DriverId);
        if (driverAccount == null)
            throw new KeyNotFoundException("Không tìm thấy tài khoản ví của tài xế.");

        var systemAccount = await _paymentAccountRepo.GetByOwnerIdAsync(SystemConstants.SystemOwnerId);
        if (systemAccount == null)
            throw new KeyNotFoundException("Không tìm thấy tài khoản ví hệ thống của sàn.");

        // 2. Giả lập trừ tiền thẻ qua cổng thanh toán (Card Payment Gateway)
        // Tạm thời cho mặc định là thanh toán thẻ thành công
        bool isCardSuccess = await _paymentGateway.ChargeCardAsync(request.PaymentToken, request.Amount + request.TipAmount);

        if (!isCardSuccess)
        {
            var failedPayment = new Payments
            {
                PaymentId = Guid.NewGuid(),
                TripId = request.TripId,
                Amount = request.Amount + request.TipAmount,
                PaymentMethod = "CARD",
                Status = "FAILED",
                IdempotencyKey = idempotencyKey,
                CreatedAt = DateTime.UtcNow
            };
            await _paymentRepo.AddPaymentAsync(failedPayment);

            return new PaymentResponseDto(
                failedPayment.PaymentId,
                failedPayment.TripId,
                failedPayment.Amount,
                failedPayment.Status,
                "Thanh toán qua thẻ ngân hàng thất bại."
            );
        }

        // Cộng tiền vào ví tài xế và sàn
        await _paymentAccountRepo.UpdateBalanceAsync(driverAccount.AccountId, driverAccount.Balance + driverTotalReceive);
        await _paymentAccountRepo.UpdateBalanceAsync(systemAccount.AccountId, systemAccount.Balance + platformFee);

        // 4. Lưu lịch sử thanh toán thành công
        var successPayment = new Payments
        {
            PaymentId = Guid.NewGuid(),
            TripId = request.TripId,
            Amount = request.Amount + request.TipAmount,
            PaymentMethod = "CARD",
            Status = "SUCCESS",
            IdempotencyKey = idempotencyKey,
            CreatedAt = DateTime.UtcNow
        };
        await _paymentRepo.AddPaymentAsync(successPayment);

        // Ghi sổ cái:
        // 1. Cước xe vào ví tài xế
        await _ledgerRepo.AddLedgerEntryAsync(new LedgerEntries
        {
            EntryId = Guid.NewGuid(),
            PaymentId = successPayment.PaymentId,
            FromAccountId = SystemConstants.CardGatewayAccountId,
            ToAccountId = driverAccount.AccountId,
            Amount = driverTripFare,
            Description = $"Thanh toán thẻ cuốc xe {request.TripId} vào ví tài xế (80%)",
            CreatedAt = DateTime.UtcNow
        });

        // 2. Tiền Tip vào ví tài xế (nếu có)
        if (request.TipAmount > 0)
        {
            await _ledgerRepo.AddLedgerEntryAsync(new LedgerEntries
            {
                EntryId = Guid.NewGuid(),
                PaymentId = successPayment.PaymentId,
                FromAccountId = SystemConstants.CardGatewayAccountId,
                ToAccountId = driverAccount.AccountId,
                Amount = request.TipAmount,
                Description = $"Tiền boa (Tip) thẻ cuốc xe {request.TripId} vào ví tài xế",
                CreatedAt = DateTime.UtcNow
            });
        }

        // 3. Phí sàn thu về ví sàn
        await _ledgerRepo.AddLedgerEntryAsync(new LedgerEntries
        {
            EntryId = Guid.NewGuid(),
            PaymentId = successPayment.PaymentId,
            FromAccountId = SystemConstants.CardGatewayAccountId,
            ToAccountId = systemAccount.AccountId,
            Amount = platformFee,
            Description = $"Phí nền tảng cuốc xe {request.TripId} qua thẻ (20%)",
            CreatedAt = DateTime.UtcNow
        });

        return new PaymentResponseDto(
            successPayment.PaymentId,
            successPayment.TripId,
            successPayment.Amount,
            successPayment.Status,
            "Thanh toán qua thẻ thành công."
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