using Moq;
using PaymentService.Application.DTOs;
using PaymentService.Application.Interfaces;
using PaymentService.Application.Services;
using PaymentService.Domain.Common;
using PaymentService.Domain.Entities;
using PaymentService.Domain.Enums;
using PaymentService.Domain.Interfaces;

namespace PaymentService.Tests;

public class PaymentProcessingServiceTests
{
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
        var driverId = Guid.NewGuid();
        var tripId = Guid.NewGuid();

        var riderAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = riderId,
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

        accountRepository
            .Setup(repository =>
                repository.GetByOwnerIdAsync(riderId))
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

        var service = new PaymentProcessingService(
            paymentRepository.Object,
            accountRepository.Object,
            ledgerRepository.Object,
            paymentGateway.Object);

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
            repository.UpdateBalanceAsync(
                riderAccount.AccountId,
                3900m),
            Times.Once);

        accountRepository.Verify(repository =>
            repository.UpdateBalanceAsync(
                driverAccount.AccountId,
                1900m),
            Times.Once);

        accountRepository.Verify(repository =>
            repository.UpdateBalanceAsync(
                systemAccount.AccountId,
                200m),
            Times.Once);

        paymentRepository.Verify(repository =>
            repository.AddPaymentAsync(
                It.Is<Payments>(payment =>
                    payment.Status == "SUCCESS" &&
                    payment.Amount == 1100m &&
                    payment.PaymentMethod == "WALLET")),
            Times.Once);

        ledgerRepository.Verify(repository =>
            repository.AddLedgerEntryAsync(
                It.IsAny<LedgerEntries>()),
            Times.Exactly(3));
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
        var driverId = Guid.NewGuid();
        var tripId = Guid.NewGuid();

        var riderAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = riderId,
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

        accountRepository
            .Setup(repository =>
                repository.GetByOwnerIdAsync(riderId))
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

        var service = new PaymentProcessingService(
            paymentRepository.Object,
            accountRepository.Object,
            ledgerRepository.Object,
            paymentGateway.Object);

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

        accountRepository.Verify(repository =>
            repository.UpdateBalanceAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);

        paymentRepository.Verify(repository =>
            repository.AddPaymentAsync(
                It.Is<Payments>(payment =>
                    payment.Status == "FAILED" &&
                    payment.Amount == 1100m &&
                    payment.PaymentMethod == "WALLET")),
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
        var driverId = Guid.NewGuid();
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
            .ReturnsAsync(true);

        var service = new PaymentProcessingService(
            paymentRepository.Object,
            accountRepository.Object,
            ledgerRepository.Object,
            paymentGateway.Object);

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
            repository.UpdateBalanceAsync(
                driverAccount.AccountId,
                1900m),
            Times.Once);

        accountRepository.Verify(repository =>
            repository.UpdateBalanceAsync(
                systemAccount.AccountId,
                200m),
            Times.Once);

        paymentRepository.Verify(repository =>
            repository.AddPaymentAsync(
                It.Is<Payments>(payment =>
                    payment.Status == "SUCCESS" &&
                    payment.Amount == 1100m &&
                    payment.PaymentMethod == "CARD")),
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

        var service = new PaymentProcessingService(
            paymentRepository.Object,
            accountRepository.Object,
            ledgerRepository.Object,
            paymentGateway.Object);

        var request = new PaymentRequestDto(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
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
        var driverId = Guid.NewGuid();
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
            .ReturnsAsync(false);

        var service = new PaymentProcessingService(
            paymentRepository.Object,
            accountRepository.Object,
            ledgerRepository.Object,
            paymentGateway.Object);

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

        Assert.Equal("FAILED", result.Status);
        Assert.Equal(1100m, result.Amount);

        paymentGateway.Verify(gateway =>
            gateway.ChargeCardAsync(
                "token_123",
                1100m),
            Times.Once);

        accountRepository.Verify(repository =>
            repository.UpdateBalanceAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);

        paymentRepository.Verify(repository =>
            repository.AddPaymentAsync(
                It.Is<Payments>(payment =>
                    payment.Status == "FAILED" &&
                    payment.Amount == 1100m &&
                    payment.PaymentMethod == "CARD")),
            Times.Once);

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
            OwnerId = Guid.NewGuid(),
            AccountType = "RIDER",
            Balance = 1000m,
            Currency = "VND"
        };

        var driverAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = Guid.NewGuid(),
            AccountType = "DRIVER",
            Balance = 1000m,
            Currency = "VND"
        };

        var systemAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = Guid.NewGuid(),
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

        accountRepository
            .Setup(repository =>
                repository.GetByIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Guid accountId) =>
                accounts[accountId]);

        accountRepository
            .Setup(repository =>
                repository.UpdateBalanceAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<decimal>()))
            .Callback<Guid, decimal>((accountId, newBalance) =>
            {
                accounts[accountId].Balance = newBalance;
            })
            .Returns(Task.CompletedTask);

        ledgerRepository
            .Setup(repository =>
                repository.GetByPaymentIdAsync(paymentId))
            .ReturnsAsync(originalLedgerEntries);

        var service = new PaymentProcessingService(
            paymentRepository.Object,
            accountRepository.Object,
            ledgerRepository.Object,
            paymentGateway.Object);

        var result =
            await service.RefundAsync(paymentId);

        Assert.Equal("REFUNDED", result.Status);
        Assert.Equal(1000m, result.Amount);

        Assert.Equal(2000m, riderAccount.Balance);
        Assert.Equal(200m, driverAccount.Balance);
        Assert.Equal(300m, systemAccount.Balance);

        paymentRepository.Verify(repository =>
            repository.UpdateStatusAsync(
                paymentId,
                "REFUNDED"),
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
    public async Task RefundPayment_WhenAlreadyRefunded_ThrowsInvalidOperationException()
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

        var service = new PaymentProcessingService(
            paymentRepository.Object,
            accountRepository.Object,
            ledgerRepository.Object,
            paymentGateway.Object);

        var exception =
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.RefundAsync(paymentId));

        Assert.Contains(
            "đã được hoàn tiền trước đó",
            exception.Message);

        ledgerRepository.Verify(repository =>
            repository.GetByPaymentIdAsync(
                It.IsAny<Guid>()),
            Times.Never);

        accountRepository.Verify(repository =>
            repository.UpdateBalanceAsync(
                It.IsAny<Guid>(),
                It.IsAny<decimal>()),
            Times.Never);

        paymentRepository.Verify(repository =>
            repository.UpdateStatusAsync(
                It.IsAny<Guid>(),
                It.IsAny<string>()),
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
            OwnerId = Guid.NewGuid(),
            AccountType = "DRIVER",
            Balance = 1900m,
            Currency = "VND"
        };

        var systemAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = Guid.NewGuid(),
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

        accountRepository
            .Setup(repository =>
                repository.GetByIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Guid accountId) =>
                accounts[accountId]);

        accountRepository
            .Setup(repository =>
                repository.UpdateBalanceAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<decimal>()))
            .Callback<Guid, decimal>((accountId, newBalance) =>
            {
                accounts[accountId].Balance = newBalance;
            })
            .Returns(Task.CompletedTask);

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

        var service = new PaymentProcessingService(
            paymentRepository.Object,
            accountRepository.Object,
            ledgerRepository.Object,
            paymentGateway.Object);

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
            repository.UpdateStatusAsync(
                paymentId,
                "REFUNDED"),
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

        var service = new PaymentProcessingService(
            paymentRepository.Object,
            accountRepository.Object,
            ledgerRepository.Object,
            paymentGateway.Object);

        var request = new PaymentRequestDto(
            tripId,
            Guid.NewGuid(),
            Guid.NewGuid(),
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
            repository.UpdateBalanceAsync(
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

        var service = new PaymentProcessingService(
            paymentRepository.Object,
            accountRepository.Object,
            ledgerRepository.Object,
            paymentGateway.Object);

        var request = new PaymentRequestDto(
            Guid.Empty,
            Guid.NewGuid(),
            Guid.NewGuid(),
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

        var service = new PaymentProcessingService(
            paymentRepository.Object,
            accountRepository.Object,
            ledgerRepository.Object,
            paymentGateway.Object);

        var request = new PaymentRequestDto(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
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

        var service = new PaymentProcessingService(
            paymentRepository.Object,
            accountRepository.Object,
            ledgerRepository.Object,
            paymentGateway.Object);

        var request = new PaymentRequestDto(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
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
}