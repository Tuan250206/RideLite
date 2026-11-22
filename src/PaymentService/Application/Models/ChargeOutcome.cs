namespace PaymentService.Application.Models;

public enum ChargeStatus { Charged, Pending, Failed }

public record ChargeOutcome(Guid PaymentId, ChargeStatus Status, string Message);

public record PayoutOutcome(Guid PaymentId, string Status, string Message);