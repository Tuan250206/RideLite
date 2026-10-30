namespace PaymentService.Domain.Entities;

public class PaymentAccounts
{
    public Guid AccountId { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; } // rider_id, driver_id hoặc system_id
    public string AccountType { get; set; } = string.Empty; // RIDER, DRIVER, SYSTEM
    public decimal Balance { get; set; }
    public string Currency { get; set; } = "VND";
}