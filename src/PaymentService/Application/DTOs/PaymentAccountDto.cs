using PaymentService.Domain.Enums;

namespace PaymentService.Application.DTOs;

public record CreatePaymentAccountRequestDto(
    string OwnerId,
    PaymentAccountType AccountType,
    decimal InitialBalance
);

public record TopUpBalanceRequestDto(
    decimal Amount
);

public record PaymentAccountResponseDto(
    Guid AccountId,
    string OwnerId,
    string AccountType,
    decimal Balance,
    string Currency
);