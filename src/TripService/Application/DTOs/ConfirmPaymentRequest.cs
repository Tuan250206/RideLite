namespace TripService.Application.DTOs;

public class ConfirmPaymentRequest
{
    public string PaymentMethod { get; set; } = string.Empty;
    public string? PaymentToken { get; set; }
}
