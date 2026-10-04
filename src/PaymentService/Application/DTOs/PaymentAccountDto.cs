using PaymentService.Domain.Enums;

namespace PaymentService.Application.DTOs;

public record CreatePaymentAccountRequestDto(
    Guid OwnerId,
    PaymentAccountType AccountType,
    decimal InitialBalance
);

public record TopUpBalanceRequestDto(
    decimal Amount
);

public record PaymentAccountResponseDto(
    Guid AccountId,
    Guid OwnerId,
    string AccountType,
    decimal Balance,
    string Currency
);