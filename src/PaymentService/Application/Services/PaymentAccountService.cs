using PaymentService.Application.DTOs;
using PaymentService.Application.Interfaces;
using PaymentService.Domain.Entities;
using PaymentService.Domain.Enums;
using PaymentService.Domain.Interfaces;

namespace PaymentService.Application.Services;

public class PaymentAccountService : IPaymentAccountService
{
    private readonly IPaymentAccountRepository _paymentAccountRepo;

    public PaymentAccountService(IPaymentAccountRepository paymentAccountRepo)
    {
        _paymentAccountRepo = paymentAccountRepo;
    }

    public async Task<PaymentAccountResponseDto> CreatePaymentAccountAsync(CreatePaymentAccountRequestDto request)
    {
        if (request.AccountType == PaymentAccountType.SYSTEM)
        {
            throw new InvalidOperationException("Tài khoản SYSTEM là tài khoản cố định và không được tạo qua API.");
        }
        var existing = await _paymentAccountRepo.GetByOwnerIdAsync(request.OwnerId);
        if (existing != null)
        {
            return new PaymentAccountResponseDto(
                existing.AccountId,
                existing.OwnerId,
                existing.AccountType,
                existing.Balance,
                existing.Currency
            );
        }

        var newPaymentAccount = new PaymentAccounts
        {
            AccountId = Guid.NewGuid(),
            OwnerId = request.OwnerId,
            AccountType = request.AccountType.ToString(),
            Balance = request.InitialBalance >= 0 ? request.InitialBalance : 0,
            Currency = "VND"
        };

        await _paymentAccountRepo.AddPaymentAccountAsync(newPaymentAccount);

        return new PaymentAccountResponseDto(
            newPaymentAccount.AccountId,
            newPaymentAccount.OwnerId,
            newPaymentAccount.AccountType,
            newPaymentAccount.Balance,
            newPaymentAccount.Currency
        );
    }

    public async Task<PaymentAccountResponseDto?> GetPaymentAccountByIdAsync(Guid paymentAccountId)
    {
        var paymentAccount = await _paymentAccountRepo.GetByIdAsync(paymentAccountId);
        if (paymentAccount == null) return null;

        return new PaymentAccountResponseDto(
            paymentAccount.AccountId,
            paymentAccount.OwnerId,
            paymentAccount.AccountType,
            paymentAccount.Balance,
            paymentAccount.Currency
        );
    }

    public async Task<PaymentAccountResponseDto?> GetPaymentAccountByOwnerIdAsync(string ownerId)
    {
        var paymentAccount = await _paymentAccountRepo.GetByOwnerIdAsync(ownerId);
        if (paymentAccount == null) return null;

        return new PaymentAccountResponseDto(
            paymentAccount.AccountId,
            paymentAccount.OwnerId,
            paymentAccount.AccountType,
            paymentAccount.Balance,
            paymentAccount.Currency
        );
    }

    public async Task<PaymentAccountResponseDto?> TopUpBalanceAsync(Guid paymentAccountId, decimal amount)
    {
        if (amount <= 0) return null;

        var paymentAccount = await _paymentAccountRepo.GetByIdAsync(paymentAccountId);
        if (paymentAccount == null) return null;

        // Cộng bằng $inc rồi đọc lại số dư thật: nếu có giao dịch khác chen vào
        // giữa hai bước thì số trả về vẫn đúng, không bị ghi đè.
        if (!await _paymentAccountRepo.CreditAsync(paymentAccountId, amount))
            return null;

        var updatedAccount = await _paymentAccountRepo.GetByIdAsync(paymentAccountId);
        if (updatedAccount == null) return null;

        return new PaymentAccountResponseDto(
            updatedAccount.AccountId,
            updatedAccount.OwnerId,
            updatedAccount.AccountType,
            updatedAccount.Balance,
            updatedAccount.Currency
        );
    }
}