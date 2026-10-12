namespace PaymentService.Application.DTOs;

//Kết quả trả về cho Client:
public record PaymentResponseDto(
    Guid PaymentId,
    Guid TripId,
    decimal Amount,
    string Status,
    string Message
);