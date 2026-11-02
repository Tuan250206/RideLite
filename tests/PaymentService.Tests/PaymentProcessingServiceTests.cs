using System.Text.Json;
using Moq;
using PaymentService.Application.DTOs;
using PaymentService.Application.Events;
using PaymentService.Application.Factories;
using PaymentService.Application.Interfaces;
using PaymentService.Application.Models;
using PaymentService.Application.Processors;
using PaymentService.Application.Services;
using PaymentService.Domain.Common;
using PaymentService.Domain.Entities;
using PaymentService.Domain.Enums;
using PaymentService.Domain.Interfaces;

namespace PaymentService.Tests;

public class PaymentProcessingServiceTests
{
    // Tạo service với factory thật + 2 processor thật (WALLET/CARD),
    // dùng chung mock repo/gateway để verify được số lần gọi.
    private static PaymentProcessingService CreateService(
        Mock<IPaymentRepository> paymentRepository,
        Mock<IPaymentAccountRepository> accountRepository,
        Mock<ILedgerEntryRepository> ledgerRepository,
        Mock<IPaymentGateway> paymentGateway)
    {
        var processorFactory = new PaymentMethodProcessorFactory(
            new IPaymentMethodProcessor[]
            {
                new WalletPaymentProcessor(
                    paymentRepository.Object,
                    accountRepository.Object,
                    ledgerRepository.Object),
                new CardPaymentProcessor(
                    paymentRepository.Object,
                    accountRepository.Object,
                    ledgerRepository.Object,
                    paymentGateway.Object)
            });

        return new PaymentProcessingService(
            paymentRepository.Object,
            accountRepository.Object,
            ledgerRepository.Object,
            paymentGateway.Object,
            processorFactory);
    }

    // Giả lập hành vi của repository thật trên một tập ví trong bộ nhớ:
    // trừ tiền chỉ thành công khi số dư đủ, cộng tiền thì luôn thành công.
    // Nhờ vậy test phản ánh đúng ngữ nghĩa $inc của MongoDB.
    private static void SetupAtomicBalances(
        Mock<IPaymentAccountRepository> accountRepository,
        params PaymentAccounts[] accounts)
    {
        var wallets = new Dictionary<Guid, PaymentAccounts>();
        foreach (var account in accounts)
        {
            wallets[account.AccountId] = account;
        }

        accountRepository
            .Setup(repository =>
                repository.TryDebitAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<decimal>()))
            .ReturnsAsync((Guid accountId, decimal amount) =>
            {
                if (!wallets.TryGetValue(accountId, out var wallet)) return false;
                if (wallet.Balance < amount) return false;

                wallet.Balance -= amount;
                return true;
            });

        accountRepository
            .Setup(repository =>
                repository.CreditAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<decimal>()))
            .ReturnsAsync((Guid accountId, decimal amount) =>
            {
                if (!wallets.TryGetValue(accountId, out var wallet)) return false;

                wallet.Balance += amount;
                return true;
            });
    }

    [Fact]
    public async Task WalletPayment_WithEnoughBalance_ReturnsSuccess()
    {
        var paymentRepository =
            new Mock<IPaymentRepository>();

        var accountRepository =
            new Mock<IPaymentAccountRepository>();

        var ledgerRepository =
            new Mock<ILedgerEntryRepository>();

        var paymentGateway =
            new Mock<IPaymentGateway>();

        var riderId = Guid.NewGuid();
        var driverId = Guid.NewGuid().ToString();
        var tripId = Guid.NewGuid();

        var riderAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = riderId.ToString(),
            AccountType = "RIDER",
            Balance = 5000m,
            Currency = "VND"
        };

        var driverAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = driverId,
            AccountType = "DRIVER",
            Balance = 1000m,
            Currency = "VND"
        };

        var systemAccount = new PaymentAccounts
        {
            AccountId = SystemConstants.SystemAccountId,
            OwnerId = SystemConstants.SystemOwnerId,
            AccountType = "SYSTEM",
            Balance = 0m,
            Currency = "VND"
        };

        paymentRepository
            .Setup(repository =>
                repository.GetByIdempotencyKeyAsync(
                    It.IsAny<string>()))
            .ReturnsAsync((Payments?)null);

        paymentRepository
            .Setup(repository =>
                repository.TryClaimPaymentAsync(
                    It.IsAny<Payments>()))
            .ReturnsAsync(true);

        accountRepository
            .Setup(repository =>
                repository.GetByOwnerIdAsync(riderId.ToString()))
            .ReturnsAsync(riderAccount);

        accountRepository
            .Setup(repository =>
                repository.GetByOwnerIdAsync(driverId))
            .ReturnsAsync(driverAccount);

        accountRepository
            .Setup(repository =>
                repository.GetByOwnerIdAsync(
                    SystemConstants.SystemOwnerId))
            .ReturnsAsync(systemAccount);

        SetupAtomicBalances(
            accountRepository, riderAccount, driverAccount, systemAccount);

        var service = CreateService(
            paymentRepository,
            accountRepository,
            ledgerRepository,
            paymentGateway);

        var request = new PaymentRequestDto(
            tripId,
            riderId,
            driverId,
            1000m,
            PaymentMethod.WALLET,
            100m);

        var result =
            await service.ProcessTripPaymentAsync(request);

        Assert.Equal("SUCCESS", result.Status);
        Assert.Equal(1100m, result.Amount);

        accountRepository.Verify(repository =>
            repository.TryDebitAsync(
                riderAccount.AccountId,
                1100m),
            Times.Once);

        accountRepository.Verify(repository =>
            repository.CreditAsync(
                driverAccount.AccountId,
                900m),
            Times.Once);

        accountRepository.Verify(repository =>
            repository.CreditAsync(
                systemAccount.AccountId,
                200m),
            Times.Once);

        paymentRepository.Verify(repository =>
            repository.TryClaimPaymentAsync(
                It.Is<Payments>(payment =>
                    payment.Status == "PENDING" &&
                    payment.Amount == 1100m &&
                    payment.PaymentMethod == "WALLET" &&
                    payment.IdempotencyKey == $"TRIP_PAYMENT_{tripId}")),
            Times.Once);

        paymentRepository.Verify(repository =>
            repository.UpdateStatusWithEventAsync(
                It.IsAny<Guid>(),
                "SUCCESS",
                It.Is<PendingPaymentEvent>(pendingEvent => pendingEvent.EventType == "PaymentCompletedEvent"),
                It.IsAny<string>()),
            Times.Once);

        ledgerRepository.Verify(repository =>
            repository.AddLedgerEntryAsync(
                It.IsAny<LedgerEntries>()),
            Times.Exactly(3));
    }
    // DriverId bên ngoài PaymentService KHÔNG phải GUID: MatchingService sinh ra
    // chuỗi tự do (dữ liệu seed thực tế là "DRIVER_Q5_01", "seed-q9-car4"...).
    // Test này khóa lại hợp đồng đó: nếu ai ép DriverId về GUID thì đây là chỗ đổ.
    [Fact]
    public async Task WalletPayment_WithNonGuidDriverId_ReturnsSuccess()
    {
        var paymentRepository =
            new Mock<IPaymentRepository>();

        var accountRepository =
            new Mock<IPaymentAccountRepository>();

        var ledgerRepository =
            new Mock<ILedgerEntryRepository>();

        var paymentGateway =
            new Mock<IPaymentGateway>();

        var riderId = Guid.NewGuid();
        const string driverId = "DRIVER_Q5_01";
        var tripId = Guid.NewGuid();

        var riderAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = riderId.ToString(),
            AccountType = "RIDER",
            Balance = 5000m,
            Currency = "VND"
        };

        var driverAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = driverId,
            AccountType = "DRIVER",
            Balance = 0m,
            Currency = "VND"
        };

        var systemAccount = new PaymentAccounts
        {
            AccountId = SystemConstants.SystemAccountId,
            OwnerId = SystemConstants.SystemOwnerId,
            AccountType = "SYSTEM",
            Balance = 0m,
            Currency = "VND"
        };

        paymentRepository
            .Setup(repository =>
                repository.GetByIdempotencyKeyAsync(
                    It.IsAny<string>()))
            .ReturnsAsync((Payments?)null);

        paymentRepository
            .Setup(repository =>
                repository.TryClaimPaymentAsync(
                    It.IsAny<Payments>()))
            .ReturnsAsync(true);

        accountRepository
            .Setup(repository =>
                repository.GetByOwnerIdAsync(riderId.ToString()))
            .ReturnsAsync(riderAccount);

        accountRepository
            .Setup(repository =>
                repository.GetByOwnerIdAsync(driverId))
            .ReturnsAsync(driverAccount);

        accountRepository
            .Setup(repository =>
                repository.GetByOwnerIdAsync(
                    SystemConstants.SystemOwnerId))
            .ReturnsAsync(systemAccount);

        SetupAtomicBalances(
            accountRepository, riderAccount, driverAccount, systemAccount);

        var service = CreateService(
            paymentRepository,
            accountRepository,
            ledgerRepository,
            paymentGateway);

        var request = new PaymentRequestDto(
            tripId,
            riderId,
            driverId,
            1000m,
            PaymentMethod.WALLET);

        var result =
            await service.ProcessTripPaymentAsync(request);

        Assert.Equal("SUCCESS", result.Status);

        // Ví tài xế phải được cộng đúng 80% cước (tip = 0).
        Assert.Equal(800m, driverAccount.Balance);

        // DriverId được lưu nguyên văn, không bị chuẩn hóa thành GUID.
        paymentRepository.Verify(repository =>
            repository.TryClaimPaymentAsync(
                It.Is<Payments>(payment => payment.DriverId == driverId)),
            Times.Once);
    }

    [Fact]
    public async Task WalletPayment_WithInsufficientBalance_ReturnsFailed()
    {
        var paymentRepository =
            new Mock<IPaymentRepository>();

        var accountRepository =
            new Mock<IPaymentAccountRepository>();

        var ledgerRepository =
            new Mock<ILedgerEntryRepository>();

        var paymentGateway =
            new Mock<IPaymentGateway>();

        var riderId = Guid.NewGuid();
        var driverId = Guid.NewGuid().ToString();
        var tripId = Guid.NewGuid();

        var riderAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = riderId.ToString(),
            AccountType = "RIDER",
            Balance = 500m,
            Currency = "VND"
        };

        var driverAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = driverId,
            AccountType = "DRIVER",
            Balance = 1000m,
            Currency = "VND"
        };

        var systemAccount = new PaymentAccounts
        {
            AccountId = SystemConstants.SystemAccountId,
            OwnerId = SystemConstants.SystemOwnerId,
            AccountType = "SYSTEM",
            Balance = 0m,
            Currency = "VND"
        };

        paymentRepository
            .Setup(repository =>
                repository.GetByIdempotencyKeyAsync(
                    It.IsAny<string>()))
            .ReturnsAsync((Payments?)null);

        paymentRepository
            .Setup(repository =>
                repository.TryClaimPaymentAsync(
                    It.IsAny<Payments>()))
            .ReturnsAsync(true);

        accountRepository
            .Setup(repository =>
                repository.GetByOwnerIdAsync(riderId.ToString()))
            .ReturnsAsync(riderAccount);

        accountRepository
            .Setup(repository =>
                repository.GetByOwnerIdAsync(driverId))
            .ReturnsAsync(driverAccount);

        accountRepository
            .Setup(repository =>
                repository.GetByOwnerIdAsync(
                    SystemConstants.SystemOwnerId))
            .ReturnsAsync(systemAccount);

        SetupAtomicBalances(
            accountRepository, riderAccount, driverAccount, systemAccount);

        var service = CreateService(
            paymentRepository,
            accountRepository,
            ledgerRepository,
            paymentGateway);

        var request = new PaymentRequestDto(
            tripId,
            riderId,
            driverId,
            1000m,
            PaymentMethod.WALLET,
            100m);

        var result =
            await service.ProcessTripPaymentAsync(request);

        Assert.Equal("FAILED", result.Status);
        Assert.Equal(1100m, result.Amount);

        // Lệnh trừ CÓ được gọi, nhưng thất bại vì số dư thiếu -> không chuyển tiền.
        accountRepository.Verify(repository =>
            repository.TryDebitAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Once);

        accountRepository.Verify(repository =>
            repository.CreditAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);

        paymentRepository.Verify(repository =>
            repository.TryClaimPaymentAsync(
                It.Is<Payments>(payment =>
                    payment.Status == "PENDING" &&
                    payment.Amount == 1100m &&
                    payment.PaymentMethod == "WALLET" &&
                    payment.IdempotencyKey == $"TRIP_PAYMENT_{tripId}")),
            Times.Once);

        paymentRepository.Verify(repository =>
            repository.UpdateStatusWithEventAsync(
                It.IsAny<Guid>(),
                "FAILED",
                It.Is<PendingPaymentEvent>(pendingEvent => pendingEvent.EventType == "PaymentFailedEvent"),
                It.IsAny<string>()),
            Times.Once);

        ledgerRepository.Verify(repository =>
            repository.AddLedgerEntryAsync(
                It.IsAny<LedgerEntries>()),
            Times.Never);
    }
    [Fact]
    public async Task CardPayment_WithValidToken_ReturnsSuccess()
    {
        var paymentRepository =
            new Mock<IPaymentRepository>();

        var accountRepository =
            new Mock<IPaymentAccountRepository>();

        var ledgerRepository =
            new Mock<ILedgerEntryRepository>();

        var paymentGateway =
            new Mock<IPaymentGateway>();

        var riderId = Guid.NewGuid();
        var driverId = Guid.NewGuid().ToString();
        var tripId = Guid.NewGuid();

        var driverAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = driverId,
            AccountType = "DRIVER",
            Balance = 1000m,
            Currency = "VND"
        };

        var systemAccount = new PaymentAccounts
        {
            AccountId = SystemConstants.SystemAccountId,
            OwnerId = SystemConstants.SystemOwnerId,
            AccountType = "SYSTEM",
            Balance = 0m,
            Currency = "VND"
        };

        paymentRepository
            .Setup(repository =>
                repository.GetByIdempotencyKeyAsync(
                    It.IsAny<string>()))
            .ReturnsAsync((Payments?)null);

        paymentRepository
            .Setup(repository =>
                repository.TryClaimPaymentAsync(
                    It.IsAny<Payments>()))
            .ReturnsAsync(true);

        accountRepository
            .Setup(repository =>
                repository.GetByOwnerIdAsync(driverId))
            .ReturnsAsync(driverAccount);

        accountRepository
            .Setup(repository =>
                repository.GetByOwnerIdAsync(
                    SystemConstants.SystemOwnerId))
            .ReturnsAsync(systemAccount);

        paymentGateway
            .Setup(gateway =>
                gateway.ChargeCardAsync(
                    "token_123",
                    1100m))
            .ReturnsAsync(new PaymentGatewayResult(
                PaymentGatewayStatus.SUCCEEDED,
                "txn_test_success"));

        var service = CreateService(
            paymentRepository,
            accountRepository,
            ledgerRepository,
            paymentGateway);

        var request = new PaymentRequestDto(
            tripId,
            riderId,
            driverId,
            1000m,
            PaymentMethod.CARD,
            100m,
            "token_123");

        var result =
            await service.ProcessTripPaymentAsync(request);

        Assert.Equal("SUCCESS", result.Status);
        Assert.Equal(1100m, result.Amount);

        paymentGateway.Verify(gateway =>
            gateway.ChargeCardAsync(
                "token_123",
                1100m),
            Times.Once);

        accountRepository.Verify(repository =>
            repository.CreditAsync(
                driverAccount.AccountId,
                900m),
            Times.Once);

        paymentRepository.Verify(repository =>
            repository.TryClaimPaymentAsync(
                It.Is<Payments>(payment =>
                    payment.Status == "PENDING" &&
                    payment.Amount == 1100m &&
                    payment.PaymentMethod == "CARD" &&
                    payment.IdempotencyKey == $"TRIP_PAYMENT_{tripId}")),
            Times.Once);

        paymentRepository.Verify(repository =>
            repository.UpdateStatusWithEventAsync(
                It.IsAny<Guid>(),
                "SUCCESS",
                It.Is<PendingPaymentEvent>(pendingEvent => pendingEvent.EventType == "PaymentCompletedEvent"),
                "txn_test_success"),
            Times.Once);

        ledgerRepository.Verify(repository =>
            repository.AddLedgerEntryAsync(
                It.IsAny<LedgerEntries>()),
            Times.Exactly(3));
    }
    [Fact]
    public async Task CardPayment_WithoutToken_ThrowsArgumentException()
    {
        var paymentRepository =
            new Mock<IPaymentRepository>();

        var accountRepository =
            new Mock<IPaymentAccountRepository>();

        var ledgerRepository =
            new Mock<ILedgerEntryRepository>();

        var paymentGateway =
            new Mock<IPaymentGateway>();

        var service = CreateService(
            paymentRepository,
            accountRepository,
            ledgerRepository,
            paymentGateway);

        var request = new PaymentRequestDto(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid().ToString(),
            1000m,
            PaymentMethod.CARD,
            0m,
            null);

        var exception =
            await Assert.ThrowsAsync<ArgumentException>(
                () => service.ProcessTripPaymentAsync(request));

        Assert.IsType<ArgumentException>(exception);

        Assert.Contains(
            "payment token",
            exception.Message);

        paymentGateway.Verify(gateway =>
            gateway.ChargeCardAsync(
                It.IsAny<string>(),
                It.IsAny<decimal>()),
            Times.Never);
    }
    [Fact]
    public async Task CardPayment_WhenGatewayFails_ReturnsFailed()
    {
        var paymentRepository =
            new Mock<IPaymentRepository>();

        var accountRepository =
            new Mock<IPaymentAccountRepository>();

        var ledgerRepository =
            new Mock<ILedgerEntryRepository>();

        var paymentGateway =
            new Mock<IPaymentGateway>();

        var riderId = Guid.NewGuid();
        var driverId = Guid.NewGuid().ToString();
        var tripId = Guid.NewGuid();

        var driverAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = driverId,
            AccountType = "DRIVER",
            Balance = 1000m,
            Currency = "VND"
        };

        var systemAccount = new PaymentAccounts
        {
            AccountId = SystemConstants.SystemAccountId,
            OwnerId = SystemConstants.SystemOwnerId,
            AccountType = "SYSTEM",
            Balance = 0m,
            Currency = "VND"
        };

        paymentRepository
            .Setup(repository =>
                repository.GetByIdempotencyKeyAsync(
                    It.IsAny<string>()))
            .ReturnsAsync((Payments?)null);

        paymentRepository
            .Setup(repository =>
                repository.TryClaimPaymentAsync(
                    It.IsAny<Payments>()))
            .ReturnsAsync(true);

        accountRepository
            .Setup(repository =>
                repository.GetByOwnerIdAsync(driverId))
            .ReturnsAsync(driverAccount);

        accountRepository
            .Setup(repository =>
                repository.GetByOwnerIdAsync(
                    SystemConstants.SystemOwnerId))
            .ReturnsAsync(systemAccount);

        paymentGateway
            .Setup(gateway =>
                gateway.ChargeCardAsync(
                    "token_123",
                    1100m))
            .ReturnsAsync(new PaymentGatewayResult(
                PaymentGatewayStatus.FAILED,
                null,
                "Thẻ vượt hạn mức."));

        var service = CreateService(
            paymentRepository,
            accountRepository,
            ledgerRepository,
            paymentGateway);

        var request = new PaymentRequestDto(
            tripId,
            riderId,
            driverId,
            1000m,
            PaymentMethod.CARD,
            100m,
            "token_123");

        var result =
            await service.ProcessTripPaymentAsync(request);

        paymentRepository.Verify(repository =>
            repository.UpdateStatusWithEventAsync(
                It.IsAny<Guid>(),
                "FAILED",
                It.Is<PendingPaymentEvent>(pendingEvent => pendingEvent.EventType == "PaymentFailedEvent"),
                null),
            Times.Once);

        accountRepository.Verify(repository =>
            repository.TryDebitAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);

        accountRepository.Verify(repository =>
            repository.CreditAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);

        ledgerRepository.Verify(repository =>
            repository.AddLedgerEntryAsync(
                It.IsAny<LedgerEntries>()),
            Times.Never);
    }
    [Fact]
    public async Task RefundWalletPayment_WithSuccessfulPayment_RefundsBalances()
    {
        var paymentRepository =
            new Mock<IPaymentRepository>();

        var accountRepository =
            new Mock<IPaymentAccountRepository>();

        var ledgerRepository =
            new Mock<ILedgerEntryRepository>();

        var paymentGateway =
            new Mock<IPaymentGateway>();

        var paymentId = Guid.NewGuid();
        var tripId = Guid.NewGuid();

        var riderAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = Guid.NewGuid().ToString(),
            AccountType = "RIDER",
            Balance = 1000m,
            Currency = "VND"
        };

        var driverAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = Guid.NewGuid().ToString(),
            AccountType = "DRIVER",
            Balance = 1000m,
            Currency = "VND"
        };

        var systemAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = Guid.NewGuid().ToString(),
            AccountType = "SYSTEM",
            Balance = 500m,
            Currency = "VND"
        };

        var accounts = new Dictionary<Guid, PaymentAccounts>
        {
            [riderAccount.AccountId] = riderAccount,
            [driverAccount.AccountId] = driverAccount,
            [systemAccount.AccountId] = systemAccount
        };

        var payment = new Payments
        {
            PaymentId = paymentId,
            TripId = tripId,
            Amount = 1000m,
            PaymentMethod = "WALLET",
            Status = "SUCCESS",
            IdempotencyKey = $"TRIP_PAYMENT_{tripId}",
            CreatedAt = DateTime.UtcNow
        };

        var originalLedgerEntries = new List<LedgerEntries>
        {
            new()
            {
                EntryId = Guid.NewGuid(),
                PaymentId = paymentId,
                FromAccountId = riderAccount.AccountId,
                ToAccountId = driverAccount.AccountId,
                Amount = 800m,
                Description = "Thanh toán cước cho tài xế"
            },
            new()
            {
                EntryId = Guid.NewGuid(),
                PaymentId = paymentId,
                FromAccountId = riderAccount.AccountId,
                ToAccountId = systemAccount.AccountId,
                Amount = 200m,
                Description = "Phí nền tảng"
            }
        };

        paymentRepository
            .Setup(repository =>
                repository.GetByIdAsync(paymentId))
            .ReturnsAsync(payment);

        // Request này là request DUY NHẤT chiếm được chỗ hoàn tiền.
        paymentRepository
            .Setup(repository =>
                repository.TryStartRefundAsync(paymentId))
            .ReturnsAsync(true);

        accountRepository
            .Setup(repository =>
                repository.GetByIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Guid accountId) =>
                accounts[accountId]);

        accountRepository
            .Setup(repository =>
                repository.TryDebitAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<decimal>()))
            .ReturnsAsync((Guid accountId, decimal amount) =>
            {
                if (accounts[accountId].Balance < amount) return false;
                accounts[accountId].Balance -= amount;
                return true;
            });

        accountRepository
            .Setup(repository =>
                repository.CreditAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<decimal>()))
            .ReturnsAsync((Guid accountId, decimal amount) =>
            {
                accounts[accountId].Balance += amount;
                return true;
            });

        ledgerRepository
            .Setup(repository =>
                repository.GetByPaymentIdAsync(paymentId))
            .ReturnsAsync(originalLedgerEntries);

        var service = CreateService(
            paymentRepository,
            accountRepository,
            ledgerRepository,
            paymentGateway);

        var result =
            await service.RefundAsync(paymentId);

        Assert.Equal("REFUNDED", result.Status);
        Assert.Equal(1000m, result.Amount);

        Assert.Equal(2000m, riderAccount.Balance);
        Assert.Equal(200m, driverAccount.Balance);
        Assert.Equal(300m, systemAccount.Balance);

        paymentRepository.Verify(repository =>
            repository.UpdateStatusWithEventAsync(
                paymentId,
                "REFUNDED",
                It.Is<PendingPaymentEvent>(pendingEvent =>
                    pendingEvent.EventType == "PaymentRefundedEvent"),
                It.IsAny<string>()),
            Times.Once);

        ledgerRepository.Verify(repository =>
            repository.AddLedgerEntryAsync(
                It.Is<LedgerEntries>(entry =>
                    entry.PaymentId == paymentId &&
                    entry.Description!.StartsWith("Hoàn tiền"))),
            Times.Exactly(2));

        paymentGateway.Verify(gateway =>
            gateway.RefundCardAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);
    }
    [Fact]
    public async Task RefundPayment_WhenAlreadyRefunded_ReturnsPreviousResultIdempotently()
    {
        var paymentRepository =
            new Mock<IPaymentRepository>();

        var accountRepository =
            new Mock<IPaymentAccountRepository>();

        var ledgerRepository =
            new Mock<ILedgerEntryRepository>();

        var paymentGateway =
            new Mock<IPaymentGateway>();

        var paymentId = Guid.NewGuid();

        var payment = new Payments
        {
            PaymentId = paymentId,
            TripId = Guid.NewGuid(),
            Amount = 1000m,
            PaymentMethod = "WALLET",
            Status = "REFUNDED",
            IdempotencyKey = "TRIP_PAYMENT_TEST",
            CreatedAt = DateTime.UtcNow
        };

        paymentRepository
            .Setup(repository =>
                repository.GetByIdAsync(paymentId))
            .ReturnsAsync(payment);

        var service = CreateService(
            paymentRepository,
            accountRepository,
            ledgerRepository,
            paymentGateway);

        // Gọi lại lần 2 KHÔNG ném lỗi: trả về đúng kết quả cũ (idempotent).
        var result = await service.RefundAsync(paymentId);

        Assert.Equal("REFUNDED", result.Status);
        Assert.Equal(paymentId, result.PaymentId);
        Assert.Equal(1000m, result.Amount);
        Assert.Contains("Idempotent", result.Message);

        // Không được đụng vào tiền hay sổ cái thêm lần nào nữa.
        ledgerRepository.Verify(repository =>
            repository.GetByPaymentIdAsync(
                It.IsAny<Guid>()),
            Times.Never);

        accountRepository.Verify(repository =>
            repository.TryDebitAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);

        accountRepository.Verify(repository =>
            repository.CreditAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);

        paymentRepository.Verify(repository =>
            repository.UpdateStatusWithEventAsync(
                It.IsAny<Guid>(),
                It.IsAny<string>(),
                It.IsAny<PendingPaymentEvent>(),
                It.IsAny<string>()),
            Times.Never);
    }
    [Fact]
    public async Task RefundPayment_WhenAnotherRequestAlreadyClaimed_DoesNotMoveMoneyTwice()
    {
        var paymentRepository =
            new Mock<IPaymentRepository>();

        var accountRepository =
            new Mock<IPaymentAccountRepository>();

        var ledgerRepository =
            new Mock<ILedgerEntryRepository>();

        var paymentGateway =
            new Mock<IPaymentGateway>();

        var paymentId = Guid.NewGuid();
        var tripId = Guid.NewGuid();

        var riderAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = Guid.NewGuid().ToString(),
            AccountType = "RIDER",
            Balance = 1000m,
            Currency = "VND"
        };

        var driverAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = Guid.NewGuid().ToString(),
            AccountType = "DRIVER",
            Balance = 1000m,
            Currency = "VND"
        };

        var accounts = new Dictionary<Guid, PaymentAccounts>
        {
            [riderAccount.AccountId] = riderAccount,
            [driverAccount.AccountId] = driverAccount
        };

        var payment = new Payments
        {
            PaymentId = paymentId,
            TripId = tripId,
            Amount = 800m,
            PaymentMethod = "WALLET",
            Status = "SUCCESS",
            IdempotencyKey = $"TRIP_PAYMENT_{tripId}",
            CreatedAt = DateTime.UtcNow
        };

        // Request khác đã chiếm chỗ trước -> khi đọc lại thì đã là REFUNDING.
        var claimedPayment = new Payments
        {
            PaymentId = paymentId,
            TripId = tripId,
            Amount = 800m,
            PaymentMethod = "WALLET",
            Status = "REFUNDING",
            IdempotencyKey = $"TRIP_PAYMENT_{tripId}",
            CreatedAt = DateTime.UtcNow
        };

        paymentRepository
            .SetupSequence(repository => repository.GetByIdAsync(paymentId))
            .ReturnsAsync(payment)
            .ReturnsAsync(claimedPayment);

        // Chốt chỗ thất bại: request khác đã đổi SUCCESS -> REFUNDING trước rồi.
        paymentRepository
            .Setup(repository =>
                repository.TryStartRefundAsync(paymentId))
            .ReturnsAsync(false);

        accountRepository
            .Setup(repository =>
                repository.GetByIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Guid accountId) => accounts[accountId]);

        ledgerRepository
            .Setup(repository =>
                repository.GetByPaymentIdAsync(paymentId))
            .ReturnsAsync(new List<LedgerEntries>
            {
                new()
                {
                    EntryId = Guid.NewGuid(),
                    PaymentId = paymentId,
                    FromAccountId = riderAccount.AccountId,
                    ToAccountId = driverAccount.AccountId,
                    Amount = 800m,
                    Description = "Thanh toán cước cho tài xế"
                }
            });

        var service = CreateService(
            paymentRepository,
            accountRepository,
            ledgerRepository,
            paymentGateway);

        var result = await service.RefundAsync(paymentId);

        // Trả về trạng thái thật: không lỗi, nhưng cũng không hoàn tiền lần hai.
        Assert.Equal("REFUNDING", result.Status);
        Assert.Contains("Idempotent", result.Message);

        Assert.Equal(1000m, riderAccount.Balance);
        Assert.Equal(1000m, driverAccount.Balance);

        accountRepository.Verify(repository =>
            repository.TryDebitAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);

        accountRepository.Verify(repository =>
            repository.CreditAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);

        ledgerRepository.Verify(repository =>
            repository.AddLedgerEntryAsync(
                It.IsAny<LedgerEntries>()),
            Times.Never);

        paymentGateway.Verify(gateway =>
            gateway.RefundCardAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);
    }
    [Fact]
    public async Task RefundCardPayment_WithSuccessfulGatewayRefund_RefundsBalances()
    {
        var paymentRepository =
            new Mock<IPaymentRepository>();

        var accountRepository =
            new Mock<IPaymentAccountRepository>();

        var ledgerRepository =
            new Mock<ILedgerEntryRepository>();

        var paymentGateway =
            new Mock<IPaymentGateway>();

        var paymentId = Guid.NewGuid();
        var tripId = Guid.NewGuid();

        var driverAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = Guid.NewGuid().ToString(),
            AccountType = "DRIVER",
            Balance = 1900m,
            Currency = "VND"
        };

        var systemAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = Guid.NewGuid().ToString(),
            AccountType = "SYSTEM",
            Balance = 700m,
            Currency = "VND"
        };

        var accounts = new Dictionary<Guid, PaymentAccounts>
        {
            [driverAccount.AccountId] = driverAccount,
            [systemAccount.AccountId] = systemAccount
        };

        var payment = new Payments
        {
            PaymentId = paymentId,
            TripId = tripId,
            Amount = 1100m,
            PaymentMethod = "CARD",
            Status = "SUCCESS",
            IdempotencyKey = $"TRIP_PAYMENT_{tripId}",
            CreatedAt = DateTime.UtcNow
        };

        var originalLedgerEntries = new List<LedgerEntries>
    {
        new()
        {
            EntryId = Guid.NewGuid(),
            PaymentId = paymentId,
            FromAccountId = SystemConstants.CardGatewayAccountId,
            ToAccountId = driverAccount.AccountId,
            Amount = 800m,
            Description = "Thanh toán thẻ cho tài xế"
        },
        new()
        {
            EntryId = Guid.NewGuid(),
            PaymentId = paymentId,
            FromAccountId = SystemConstants.CardGatewayAccountId,
            ToAccountId = driverAccount.AccountId,
            Amount = 100m,
            Description = "Tiền boa thẻ"
        },
        new()
        {
            EntryId = Guid.NewGuid(),
            PaymentId = paymentId,
            FromAccountId = SystemConstants.CardGatewayAccountId,
            ToAccountId = systemAccount.AccountId,
            Amount = 200m,
            Description = "Phí nền tảng thẻ"
        }
    };

        paymentRepository
            .Setup(repository =>
                repository.GetByIdAsync(paymentId))
            .ReturnsAsync(payment);

        // Request này là request DUY NHẤT chiếm được chỗ hoàn tiền.
        paymentRepository
            .Setup(repository =>
                repository.TryStartRefundAsync(paymentId))
            .ReturnsAsync(true);

        accountRepository
            .Setup(repository =>
                repository.GetByIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Guid accountId) =>
                accounts[accountId]);

        accountRepository
            .Setup(repository =>
                repository.TryDebitAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<decimal>()))
            .ReturnsAsync((Guid accountId, decimal amount) =>
            {
                if (accounts[accountId].Balance < amount) return false;
                accounts[accountId].Balance -= amount;
                return true;
            });

        accountRepository
            .Setup(repository =>
                repository.CreditAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<decimal>()))
            .ReturnsAsync((Guid accountId, decimal amount) =>
            {
                accounts[accountId].Balance += amount;
                return true;
            });

        ledgerRepository
            .Setup(repository =>
                repository.GetByPaymentIdAsync(paymentId))
            .ReturnsAsync(originalLedgerEntries);

        paymentGateway
            .Setup(gateway =>
                gateway.RefundCardAsync(
                    paymentId,
                    1100m))
            .ReturnsAsync(true);

        var service = CreateService(
            paymentRepository,
            accountRepository,
            ledgerRepository,
            paymentGateway);

        var result =
            await service.RefundAsync(paymentId);

        Assert.Equal("REFUNDED", result.Status);
        Assert.Equal(1100m, result.Amount);

        Assert.Equal(1000m, driverAccount.Balance);
        Assert.Equal(500m, systemAccount.Balance);

        paymentGateway.Verify(gateway =>
            gateway.RefundCardAsync(
                paymentId,
                1100m),
            Times.Once);

        paymentRepository.Verify(repository =>
            repository.UpdateStatusWithEventAsync(
                paymentId,
                "REFUNDED",
                It.Is<PendingPaymentEvent>(pendingEvent =>
                    pendingEvent.EventType == "PaymentRefundedEvent"),
                It.IsAny<string>()),
            Times.Once);

        ledgerRepository.Verify(repository =>
            repository.AddLedgerEntryAsync(
                It.Is<LedgerEntries>(entry =>
                    entry.PaymentId == paymentId &&
                    entry.Description!.StartsWith("Hoàn tiền"))),
            Times.Exactly(3));
    }
    [Fact]
    public async Task ProcessPayment_WhenPaymentAlreadyExists_ReturnsExistingPayment()
    {
        var paymentRepository =
            new Mock<IPaymentRepository>();

        var accountRepository =
            new Mock<IPaymentAccountRepository>();

        var ledgerRepository =
            new Mock<ILedgerEntryRepository>();

        var paymentGateway =
            new Mock<IPaymentGateway>();

        var tripId = Guid.NewGuid();
        var existingPayment = new Payments
        {
            PaymentId = Guid.NewGuid(),
            TripId = tripId,
            Amount = 1100m,
            PaymentMethod = "WALLET",
            Status = "SUCCESS",
            IdempotencyKey = $"TRIP_PAYMENT_{tripId}",
            CreatedAt = DateTime.UtcNow
        };

        paymentRepository
            .Setup(repository =>
                repository.GetByIdempotencyKeyAsync(
                    $"TRIP_PAYMENT_{tripId}"))
            .ReturnsAsync(existingPayment);

        var service = CreateService(
            paymentRepository,
            accountRepository,
            ledgerRepository,
            paymentGateway);

        var request = new PaymentRequestDto(
            tripId,
            Guid.NewGuid(),
            Guid.NewGuid().ToString(),
            1000m,
            PaymentMethod.WALLET,
            100m);

        var result =
            await service.ProcessTripPaymentAsync(request);

        Assert.Equal(existingPayment.PaymentId, result.PaymentId);
        Assert.Equal("SUCCESS", result.Status);
        Assert.Equal(1100m, result.Amount);
        Assert.Contains("Idempotent", result.Message);

        accountRepository.Verify(repository =>
            repository.TryDebitAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);

        accountRepository.Verify(repository =>
            repository.CreditAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);

        paymentRepository.Verify(repository =>
            repository.AddPaymentAsync(
                It.IsAny<Payments>()),
            Times.Never);

        ledgerRepository.Verify(repository =>
            repository.AddLedgerEntryAsync(
                It.IsAny<LedgerEntries>()),
            Times.Never);

        paymentGateway.Verify(gateway =>
            gateway.ChargeCardAsync(
                It.IsAny<string>(),
                It.IsAny<decimal>()),
            Times.Never);
    }
    [Fact]
    public async Task ProcessPayment_WithEmptyTripId_ThrowsArgumentException()
    {
        var paymentRepository =
            new Mock<IPaymentRepository>();

        var accountRepository =
            new Mock<IPaymentAccountRepository>();

        var ledgerRepository =
            new Mock<ILedgerEntryRepository>();

        var paymentGateway =
            new Mock<IPaymentGateway>();

        var service = CreateService(
            paymentRepository,
            accountRepository,
            ledgerRepository,
            paymentGateway);

        var request = new PaymentRequestDto(
            Guid.Empty,
            Guid.NewGuid(),
            Guid.NewGuid().ToString(),
            1000m,
            PaymentMethod.WALLET);

        var exception =
            await Assert.ThrowsAsync<ArgumentException>(
                () => service.ProcessTripPaymentAsync(request));

        Assert.Contains(
            "TripId",
            exception.Message);

        paymentRepository.Verify(repository =>
            repository.GetByIdempotencyKeyAsync(
                It.IsAny<string>()),
            Times.Never);
    }
    [Fact]
    public async Task ProcessPayment_WithZeroAmount_ThrowsArgumentException()
    {
        var paymentRepository = new Mock<IPaymentRepository>();
        var accountRepository = new Mock<IPaymentAccountRepository>();
        var ledgerRepository = new Mock<ILedgerEntryRepository>();
        var paymentGateway = new Mock<IPaymentGateway>();

        var service = CreateService(
            paymentRepository,
            accountRepository,
            ledgerRepository,
            paymentGateway);

        var request = new PaymentRequestDto(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid().ToString(),
            0m,
            PaymentMethod.WALLET);

        var exception =
            await Assert.ThrowsAsync<ArgumentException>(
                () => service.ProcessTripPaymentAsync(request));

        Assert.Contains(
            "Số tiền chuyến đi",
            exception.Message);

        paymentRepository.Verify(repository =>
            repository.GetByIdempotencyKeyAsync(
                It.IsAny<string>()),
            Times.Never);
    }
    [Fact]
    public async Task ProcessPayment_WithNegativeTip_ThrowsArgumentException()
    {
        var paymentRepository = new Mock<IPaymentRepository>();
        var accountRepository = new Mock<IPaymentAccountRepository>();
        var ledgerRepository = new Mock<ILedgerEntryRepository>();
        var paymentGateway = new Mock<IPaymentGateway>();

        var service = CreateService(
            paymentRepository,
            accountRepository,
            ledgerRepository,
            paymentGateway);

        var request = new PaymentRequestDto(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid().ToString(),
            1000m,
            PaymentMethod.WALLET,
            -1m);

        var exception =
            await Assert.ThrowsAsync<ArgumentException>(
                () => service.ProcessTripPaymentAsync(request));

        Assert.Contains(
            "Tiền tip",
            exception.Message);

        paymentRepository.Verify(repository =>
            repository.GetByIdempotencyKeyAsync(
                It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task CardPayment_WhenGatewayPending_ReturnsPendingAndMovesNoMoney()
    {
        var paymentRepository = new Mock<IPaymentRepository>();
        var accountRepository = new Mock<IPaymentAccountRepository>();
        var ledgerRepository = new Mock<ILedgerEntryRepository>();
        var paymentGateway = new Mock<IPaymentGateway>();

        var tripId = Guid.NewGuid();

        paymentRepository
            .Setup(repository =>
                repository.GetByIdempotencyKeyAsync(
                    It.IsAny<string>()))
            .ReturnsAsync((Payments?)null);

        paymentRepository
            .Setup(repository =>
                repository.TryClaimPaymentAsync(
                    It.IsAny<Payments>()))
            .ReturnsAsync(true);

        paymentGateway
            .Setup(gateway =>
                gateway.ChargeCardAsync(
                    "token_pending",
                    1100m))
            .ReturnsAsync(new PaymentGatewayResult(
                PaymentGatewayStatus.PENDING,
                "txn_pending_1"));

        var service = CreateService(
            paymentRepository,
            accountRepository,
            ledgerRepository,
            paymentGateway);

        var request = new PaymentRequestDto(
            tripId,
            Guid.NewGuid(),
            Guid.NewGuid().ToString(),
            1000m,
            PaymentMethod.CARD,
            100m,
            "token_pending");

        var result =
            await service.ProcessTripPaymentAsync(request);

        Assert.Equal("PENDING", result.Status);
        Assert.Equal(1100m, result.Amount);

        paymentRepository.Verify(repository =>
            repository.UpdateGatewayResultAsync(
                It.IsAny<Guid>(),
                "PENDING",
                "txn_pending_1"),
            Times.Once);

        accountRepository.Verify(repository =>
            repository.TryDebitAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);

        accountRepository.Verify(repository =>
            repository.CreditAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);

        ledgerRepository.Verify(repository =>
            repository.AddLedgerEntryAsync(
                It.IsAny<LedgerEntries>()),
            Times.Never);
    }

    [Fact]
    public async Task Retry_WhenGatewaySucceeds_CreditsMoneyAndSetsSuccess()
    {
        var paymentRepository = new Mock<IPaymentRepository>();
        var accountRepository = new Mock<IPaymentAccountRepository>();
        var ledgerRepository = new Mock<ILedgerEntryRepository>();
        var paymentGateway = new Mock<IPaymentGateway>();

        var driverId = Guid.NewGuid().ToString();
        var tripId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();

        var pendingPayment = new Payments
        {
            PaymentId = paymentId,
            TripId = tripId,
            DriverId = driverId,
            FareAmount = 1000m,
            TipAmount = 100m,
            Amount = 1100m,
            PaymentMethod = "CARD",
            Status = "PENDING",
            GatewayTransactionId = "txn_pending_1",
            IdempotencyKey = $"TRIP_PAYMENT_{tripId}",
            CreatedAt = DateTime.UtcNow
        };

        var driverAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = driverId,
            AccountType = "DRIVER",
            Balance = 0m,
            Currency = "VND"
        };

        var systemAccount = new PaymentAccounts
        {
            AccountId = SystemConstants.SystemAccountId,
            OwnerId = SystemConstants.SystemOwnerId,
            AccountType = "SYSTEM",
            Balance = 0m,
            Currency = "VND"
        };

        paymentRepository
            .Setup(repository => repository.GetByIdAsync(paymentId))
            .ReturnsAsync(pendingPayment);

        accountRepository
            .Setup(repository => repository.GetByOwnerIdAsync(driverId))
            .ReturnsAsync(driverAccount);

        accountRepository
            .Setup(repository => repository.GetByOwnerIdAsync(SystemConstants.SystemOwnerId))
            .ReturnsAsync(systemAccount);

        paymentGateway
            .Setup(gateway => gateway.GetChargeStatusAsync("txn_pending_1"))
            .ReturnsAsync(new PaymentGatewayResult(
                PaymentGatewayStatus.SUCCEEDED,
                "txn_pending_1"));

        var service = CreateService(
            paymentRepository,
            accountRepository,
            ledgerRepository,
            paymentGateway);

        var result = await service.RetryPaymentAsync(paymentId);

        Assert.Equal("SUCCESS", result.Status);

        // Phí sàn = 1000 * 20% = 200, tài xế nhận 800 + tip 100 = 900
        accountRepository.Verify(repository =>
            repository.CreditAsync(
                driverAccount.AccountId,
                900m),
            Times.Once);

        accountRepository.Verify(repository =>
            repository.CreditAsync(
                systemAccount.AccountId,
                200m),
            Times.Once);

        ledgerRepository.Verify(repository =>
            repository.AddLedgerEntryAsync(
                It.IsAny<LedgerEntries>()),
            Times.Exactly(3));

        paymentRepository.Verify(repository =>
            repository.UpdateStatusWithEventAsync(
                paymentId,
                "SUCCESS",
                It.Is<PendingPaymentEvent>(pendingEvent => pendingEvent.EventType == "PaymentCompletedEvent"),
                It.IsAny<string>()),
            Times.Once);
    }

    [Fact]
    public async Task Retry_WhenGatewayFails_SetsFailedAndMovesNoMoney()
    {
        var paymentRepository = new Mock<IPaymentRepository>();
        var accountRepository = new Mock<IPaymentAccountRepository>();
        var ledgerRepository = new Mock<ILedgerEntryRepository>();
        var paymentGateway = new Mock<IPaymentGateway>();

        var paymentId = Guid.NewGuid();

        var pendingPayment = new Payments
        {
            PaymentId = paymentId,
            TripId = Guid.NewGuid(),
            DriverId = Guid.NewGuid().ToString(),
            FareAmount = 1000m,
            TipAmount = 0m,
            Amount = 1000m,
            PaymentMethod = "CARD",
            Status = "PENDING",
            GatewayTransactionId = "txn_fail_1",
            IdempotencyKey = "TRIP_PAYMENT_x",
            CreatedAt = DateTime.UtcNow
        };

        paymentRepository
            .Setup(repository => repository.GetByIdAsync(paymentId))
            .ReturnsAsync(pendingPayment);

        paymentGateway
            .Setup(gateway => gateway.GetChargeStatusAsync("txn_fail_1"))
            .ReturnsAsync(new PaymentGatewayResult(
                PaymentGatewayStatus.FAILED,
                "txn_fail_1",
                "Giao dịch bị từ chối."));

        var service = CreateService(
            paymentRepository,
            accountRepository,
            ledgerRepository,
            paymentGateway);

        var result = await service.RetryPaymentAsync(paymentId);

        Assert.Equal("FAILED", result.Status);

        paymentRepository.Verify(repository =>
            repository.UpdateStatusWithEventAsync(
                paymentId,
                "FAILED",
                It.Is<PendingPaymentEvent>(pendingEvent => pendingEvent.EventType == "PaymentFailedEvent"),
                It.IsAny<string>()),
            Times.Once);

        accountRepository.Verify(repository =>
            repository.TryDebitAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);

        accountRepository.Verify(repository =>
            repository.CreditAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);

        ledgerRepository.Verify(repository =>
            repository.AddLedgerEntryAsync(
                It.IsAny<LedgerEntries>()),
            Times.Never);
    }

    [Fact]
    public async Task Retry_WhenGatewayStillPending_KeepsPendingAndMovesNoMoney()
    {
        var paymentRepository = new Mock<IPaymentRepository>();
        var accountRepository = new Mock<IPaymentAccountRepository>();
        var ledgerRepository = new Mock<ILedgerEntryRepository>();
        var paymentGateway = new Mock<IPaymentGateway>();

        var paymentId = Guid.NewGuid();

        var pendingPayment = new Payments
        {
            PaymentId = paymentId,
            TripId = Guid.NewGuid(),
            DriverId = Guid.NewGuid().ToString(),
            FareAmount = 1000m,
            TipAmount = 0m,
            Amount = 1000m,
            PaymentMethod = "CARD",
            Status = "PENDING",
            GatewayTransactionId = "txn_pending_2",
            IdempotencyKey = "TRIP_PAYMENT_y",
            CreatedAt = DateTime.UtcNow
        };

        paymentRepository
            .Setup(repository => repository.GetByIdAsync(paymentId))
            .ReturnsAsync(pendingPayment);

        paymentGateway
            .Setup(gateway => gateway.GetChargeStatusAsync("txn_pending_2"))
            .ReturnsAsync(new PaymentGatewayResult(
                PaymentGatewayStatus.PENDING,
                "txn_pending_2"));

        var service = CreateService(
            paymentRepository,
            accountRepository,
            ledgerRepository,
            paymentGateway);

        var result = await service.RetryPaymentAsync(paymentId);

        Assert.Equal("PENDING", result.Status);

        paymentRepository.Verify(repository =>
            repository.UpdateStatusWithEventAsync(
                It.IsAny<Guid>(),
                It.IsAny<string>(),
                It.IsAny<PendingPaymentEvent>(),
                It.IsAny<string>()),
            Times.Never);

        accountRepository.Verify(repository =>
            repository.TryDebitAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);

        accountRepository.Verify(repository =>
            repository.CreditAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);

        ledgerRepository.Verify(repository =>
            repository.AddLedgerEntryAsync(
                It.IsAny<LedgerEntries>()),
            Times.Never);
    }

    [Fact]
    public async Task Retry_WhenPaymentIsNotPending_Throws()
    {
        var paymentRepository = new Mock<IPaymentRepository>();
        var accountRepository = new Mock<IPaymentAccountRepository>();
        var ledgerRepository = new Mock<ILedgerEntryRepository>();
        var paymentGateway = new Mock<IPaymentGateway>();

        var paymentId = Guid.NewGuid();

        var successPayment = new Payments
        {
            PaymentId = paymentId,
            TripId = Guid.NewGuid(),
            DriverId = Guid.NewGuid().ToString(),
            FareAmount = 1000m,
            Amount = 1000m,
            PaymentMethod = "CARD",
            Status = "SUCCESS",
            GatewayTransactionId = "txn_done_1",
            IdempotencyKey = "TRIP_PAYMENT_z",
            CreatedAt = DateTime.UtcNow
        };

        paymentRepository
            .Setup(repository => repository.GetByIdAsync(paymentId))
            .ReturnsAsync(successPayment);

        var service = CreateService(
            paymentRepository,
            accountRepository,
            ledgerRepository,
            paymentGateway);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.RetryPaymentAsync(paymentId));

        accountRepository.Verify(repository =>
            repository.TryDebitAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);

        accountRepository.Verify(repository =>
            repository.CreditAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);

        ledgerRepository.Verify(repository =>
            repository.AddLedgerEntryAsync(
                It.IsAny<LedgerEntries>()),
            Times.Never);
    }

    [Fact]
    public async Task CardPayment_WhenClaimFails_ReturnsExistingPaymentAndDoesNotCharge()
    {
        var paymentRepository = new Mock<IPaymentRepository>();
        var accountRepository = new Mock<IPaymentAccountRepository>();
        var ledgerRepository = new Mock<ILedgerEntryRepository>();
        var paymentGateway = new Mock<IPaymentGateway>();

        var tripId = Guid.NewGuid();
        var existingPaymentId = Guid.NewGuid();

        var existingPayment = new Payments
        {
            PaymentId = existingPaymentId,
            TripId = tripId,
            DriverId = Guid.NewGuid().ToString(),
            FareAmount = 1000m,
            TipAmount = 100m,
            Amount = 1100m,
            PaymentMethod = "CARD",
            Status = "PENDING",
            IdempotencyKey = $"TRIP_PAYMENT_{tripId}",
            CreatedAt = DateTime.UtcNow
        };

        // Lần đọc thứ nhất (đường nhanh): chưa thấy gì
        // Lần đọc thứ hai (sau khi chiếm chỗ thất bại): thấy bản ghi của request kia
        paymentRepository
            .SetupSequence(repository =>
                repository.GetByIdempotencyKeyAsync(
                    It.IsAny<string>()))
            .ReturnsAsync((Payments?)null)
            .ReturnsAsync(existingPayment);

        // Chiếm chỗ bị trùng khoá -> có request khác đang xử lý
        paymentRepository
            .Setup(repository =>
                repository.TryClaimPaymentAsync(
                    It.IsAny<Payments>()))
            .ReturnsAsync(false);

        var service = CreateService(
            paymentRepository,
            accountRepository,
            ledgerRepository,
            paymentGateway);

        var request = new PaymentRequestDto(
            tripId,
            Guid.NewGuid(),
            Guid.NewGuid().ToString(),
            1000m,
            PaymentMethod.CARD,
            100m,
            "token_123");

        var result = await service.ProcessTripPaymentAsync(request);

        Assert.Equal("PENDING", result.Status);
        Assert.Equal(existingPaymentId, result.PaymentId);

        // Không được gọi cổng thanh toán -> không trừ tiền lần hai
        paymentGateway.Verify(gateway =>
            gateway.ChargeCardAsync(
                It.IsAny<string>(),
                It.IsAny<decimal>()),
            Times.Never);

        accountRepository.Verify(repository =>
            repository.TryDebitAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);

        accountRepository.Verify(repository =>
            repository.CreditAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);

        ledgerRepository.Verify(repository =>
            repository.AddLedgerEntryAsync(
                It.IsAny<LedgerEntries>()),
            Times.Never);
    }
    
    [Fact]
    public async Task WalletPayment_WhenTwoRequestsRunConcurrently_OnlyOneMovesMoney()
    {
        var paymentRepository = new Mock<IPaymentRepository>();
        var accountRepository = new Mock<IPaymentAccountRepository>();
        var ledgerRepository = new Mock<ILedgerEntryRepository>();
        var paymentGateway = new Mock<IPaymentGateway>();

        var riderId = Guid.NewGuid();
        var driverId = Guid.NewGuid().ToString();
        var tripId = Guid.NewGuid();

        var riderAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = riderId.ToString(),
            AccountType = "RIDER",
            Balance = 5000m,
            Currency = "VND"
        };

        var driverAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = driverId,
            AccountType = "DRIVER",
            Balance = 1000m,
            Currency = "VND"
        };

        var systemAccount = new PaymentAccounts
        {
            AccountId = SystemConstants.SystemAccountId,
            OwnerId = SystemConstants.SystemOwnerId,
            AccountType = "SYSTEM",
            Balance = 0m,
            Currency = "VND"
        };

        // Vùng "database" giả: dùng lock để mô phỏng tính nguyên tử
        // của unique index trên IdempotencyKey trong MongoDB.
        var dbLock = new object();
        var storedPayment = (Payments?)null;

        // Trễ 30ms khi đọc -> cả 2 request đều lọt qua "đường nhanh"
        // trước khi request nào kịp chiếm chỗ.
        paymentRepository
            .Setup(repository =>
                repository.GetByIdempotencyKeyAsync(
                    It.IsAny<string>()))
            .Returns(async () =>
            {
                await Task.Delay(30);

                lock (dbLock)
                {
                    return storedPayment;
                }
            });

        // Mô phỏng InsertOneAsync + unique index: chỉ 1 request thắng.
        paymentRepository
            .Setup(repository =>
                repository.TryClaimPaymentAsync(
                    It.IsAny<Payments>()))
            .Returns(async (Payments payment) =>
            {
                await Task.Delay(50);

                lock (dbLock)
                {
                    if (storedPayment != null)
                    {
                        return false;
                    }

                    storedPayment = payment;
                    return true;
                }
            });

        // Ghi trạng thái vào "database" giả cho nhất quán
        paymentRepository
            .Setup(repository =>
                repository.UpdateStatusWithEventAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<string>(),
                    It.IsAny<PendingPaymentEvent>(),
                    It.IsAny<string>()))
            .Callback((Guid paymentId, string status, PendingPaymentEvent pendingEvent, string gatewayTransactionId) =>
            {
                lock (dbLock)
                {
                    if (storedPayment != null &&
                        storedPayment.PaymentId == paymentId)
                    {
                        storedPayment.Status = status;
                    }
                }
            })
            .Returns(Task.CompletedTask);

        accountRepository
            .Setup(repository =>
                repository.GetByOwnerIdAsync(riderId.ToString()))
            .ReturnsAsync(riderAccount);

        accountRepository
            .Setup(repository =>
                repository.GetByOwnerIdAsync(driverId))
            .ReturnsAsync(driverAccount);

        accountRepository
            .Setup(repository =>
                repository.GetByOwnerIdAsync(
                    SystemConstants.SystemOwnerId))
            .ReturnsAsync(systemAccount);

        SetupAtomicBalances(
            accountRepository, riderAccount, driverAccount, systemAccount);

        var service = CreateService(
            paymentRepository,
            accountRepository,
            ledgerRepository,
            paymentGateway);

        var request = new PaymentRequestDto(
            tripId,
            riderId,
            driverId,
            1000m,
            PaymentMethod.WALLET,
            100m);

        // Bắn 2 request đồng thời cho cùng 1 TripId
        var firstCall = service.ProcessTripPaymentAsync(request);
        var secondCall = service.ProcessTripPaymentAsync(request);

        var results = await Task.WhenAll(firstCall, secondCall);

        // 1. Cả 2 đều thử chiếm chỗ, nhưng chỉ 1 thắng
        paymentRepository.Verify(repository =>
            repository.TryClaimPaymentAsync(
                It.IsAny<Payments>()),
            Times.Exactly(2));

        // 2. Tiền chỉ được chuyển ĐÚNG 1 LẦN: 1 lần trừ ví khách
        //    + 2 lần cộng ví tài xế và sàn.
        accountRepository.Verify(repository =>
            repository.TryDebitAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Once);

        accountRepository.Verify(repository =>
            repository.CreditAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Exactly(2));

        // 3. Sổ cái chỉ ghi 1 lần cho cuốc xe (cước 80% + tip + phí sàn)
        ledgerRepository.Verify(repository =>
            repository.AddLedgerEntryAsync(
                It.IsAny<LedgerEntries>()),
            Times.Exactly(3));

        // 4. Cả 2 request cùng trỏ về 1 bản ghi thanh toán duy nhất
        Assert.All(results, result =>
            Assert.Equal(results[0].PaymentId, result.PaymentId));

        // 5. Đúng 1 request là "chủ", 1 request bị chặn idempotent
        Assert.Single(results, result =>
            result.Message.Contains("Idempotent"));
    }

    [Fact]
    public async Task WalletPayment_AfterFailedPayment_CanRetryOnceBalanceIsToppedUp()
    {
        var paymentRepository = new Mock<IPaymentRepository>();
        var accountRepository = new Mock<IPaymentAccountRepository>();
        var ledgerRepository = new Mock<ILedgerEntryRepository>();
        var paymentGateway = new Mock<IPaymentGateway>();

        var riderId = Guid.NewGuid();
        var driverId = Guid.NewGuid().ToString();
        var tripId = Guid.NewGuid();

        var riderAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = riderId.ToString(),
            AccountType = "RIDER",
            Balance = 500m, // không đủ cho cuốc 1100
            Currency = "VND"
        };

        var driverAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = driverId,
            AccountType = "DRIVER",
            Balance = 0m,
            Currency = "VND"
        };

        var systemAccount = new PaymentAccounts
        {
            AccountId = SystemConstants.SystemAccountId,
            OwnerId = SystemConstants.SystemOwnerId,
            AccountType = "SYSTEM",
            Balance = 0m,
            Currency = "VND"
        };

        // "Database" giả: chỉ giữ đúng 1 bản ghi cho mỗi IdempotencyKey
        var storedPayment = (Payments?)null;

        paymentRepository
            .Setup(repository => repository.GetByIdempotencyKeyAsync(It.IsAny<string>()))
            .ReturnsAsync(() => storedPayment);

        paymentRepository
            .Setup(repository => repository.TryClaimPaymentAsync(It.IsAny<Payments>()))
            .ReturnsAsync((Payments payment) =>
            {
                if (storedPayment != null)
                {
                    return false;
                }

                storedPayment = payment;
                return true;
            });

        paymentRepository
            .Setup(repository =>
                repository.UpdateStatusWithEventAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<string>(),
                    It.IsAny<PendingPaymentEvent>(),
                    It.IsAny<string>()))
            .Callback((Guid paymentId, string status, PendingPaymentEvent pendingEvent, string gatewayTransactionId) =>
            {
                if (storedPayment != null && storedPayment.PaymentId == paymentId)
                {
                    storedPayment.Status = status;
                }
            })
            .Returns(Task.CompletedTask);

        paymentRepository
            .Setup(repository => repository.TryReclaimFailedAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Guid paymentId) =>
            {
                if (storedPayment == null ||
                    storedPayment.PaymentId != paymentId ||
                    storedPayment.Status != "FAILED")
                {
                    return false;
                }

                storedPayment.Status = "PENDING";
                return true;
            });

        accountRepository
            .Setup(repository => repository.GetByOwnerIdAsync(riderId.ToString()))
            .ReturnsAsync(riderAccount);

        accountRepository
            .Setup(repository => repository.GetByOwnerIdAsync(driverId))
            .ReturnsAsync(driverAccount);

        accountRepository
            .Setup(repository =>
                repository.GetByOwnerIdAsync(SystemConstants.SystemOwnerId))
            .ReturnsAsync(systemAccount);

        // Trừ/cộng theo số dư thật: lần 1 thiếu tiền -> false, sau khi nạp -> true.
        SetupAtomicBalances(
            accountRepository, riderAccount, driverAccount, systemAccount);

        var service = CreateService(
            paymentRepository,
            accountRepository,
            ledgerRepository,
            paymentGateway);

        var request = new PaymentRequestDto(
            tripId,
            riderId,
            driverId,
            1000m,
            PaymentMethod.WALLET,
            100m);

        // Lần 1: ví không đủ tiền -> FAILED
        var firstAttempt = await service.ProcessTripPaymentAsync(request);

        Assert.Equal("FAILED", firstAttempt.Status);

        // Khách nạp thêm tiền vào ví
        riderAccount.Balance = 5000m;

        // Lần 2: không được trả ngay kết quả FAILED cũ, mà phải thử lại
        var secondAttempt = await service.ProcessTripPaymentAsync(request);

        Assert.Equal("SUCCESS", secondAttempt.Status);

        // Thử lại trên CÙNG giao dịch, không tạo bản ghi mới
        Assert.Equal(firstAttempt.PaymentId, secondAttempt.PaymentId);

        paymentRepository.Verify(
            repository => repository.TryReclaimFailedAsync(firstAttempt.PaymentId),
            Times.Once);

        // Chỉ chuyển tiền 1 lần: cước 80% + tip + phí sàn
        ledgerRepository.Verify(
            repository => repository.AddLedgerEntryAsync(It.IsAny<LedgerEntries>()),
            Times.Exactly(3));
    }

    // Outbox chỉ đúng nếu payload ghi ra rồi đọc lại được y nguyên.
    // Lỗi thật đã từng xảy ra: factory serialize camelCase nhưng worker đọc bằng
    // options mặc định (case-sensitive) -> mọi field về giá trị rỗng.
    [Fact]
    public void PaymentEventFactory_PayloadRoundTrips_WithoutLosingFields()
    {
        var payment = new Payments
        {
            TripId = Guid.NewGuid(),
            RiderId = Guid.NewGuid(),
            DriverId = Guid.NewGuid().ToString(),
            Amount = 1100m
        };

        var completed = PaymentEventFactory.ForSuccess(payment);
        var restored = JsonSerializer.Deserialize<PaymentCompletedEvent>(
            completed.Payload, PaymentEventFactory.JsonOptions);

        Assert.NotNull(restored);
        Assert.Equal(payment.TripId, restored!.TripId);
        Assert.Equal(payment.PaymentId, restored.PaymentId);
        Assert.Equal(payment.RiderId, restored.RiderId);
        Assert.Equal(payment.DriverId.ToString(), restored.DriverId);
        Assert.Equal(payment.Amount, restored.Amount);

        var failed = PaymentEventFactory.ForFailed(payment, "Ví không đủ tiền.");
        var restoredFailed = JsonSerializer.Deserialize<PaymentFailedEvent>(
            failed.Payload, PaymentEventFactory.JsonOptions);

        Assert.NotNull(restoredFailed);
        Assert.Equal(payment.TripId, restoredFailed!.TripId);
        Assert.Equal(payment.RiderId, restoredFailed.RiderId);
        Assert.Equal("Ví không đủ tiền.", restoredFailed.Reason);

        var refunded = PaymentEventFactory.ForRefunded(payment);
        var restoredRefunded = JsonSerializer.Deserialize<PaymentRefundedEvent>(
            refunded.Payload, PaymentEventFactory.JsonOptions);

        Assert.NotNull(restoredRefunded);
        Assert.Equal(payment.TripId, restoredRefunded!.TripId);
        Assert.Equal(payment.PaymentId, restoredRefunded.PaymentId);
        Assert.Equal(payment.RiderId, restoredRefunded.RiderId);
        Assert.Equal(payment.DriverId.ToString(), restoredRefunded.DriverId);
        Assert.Equal(payment.Amount, restoredRefunded.Amount);

        // Serialize và deserialize phải dùng CHUNG một options.
        Assert.True(PaymentEventFactory.JsonOptions.PropertyNameCaseInsensitive);
    }
}