using PaymentService.Domain.Enums;
namespace PaymentService.Application.DTOs;

//Dữ liệu gửi từ Client/TripService sang:
public record PaymentRequestDto(
    Guid TripId,
    Guid RiderId,
    string DriverId,
    decimal Amount,
    PaymentMethod Method,
    decimal TipAmount = 0m,
    string? PaymentToken = null
);