namespace PaymentService.Domain.Entities;

public class LedgerEntries
{
    public Guid EntryId { get; set; } = Guid.NewGuid();
    public Guid PaymentId { get; set; }
    public Guid FromAccountId { get; set; }
    public Guid ToAccountId { get; set; }
    public decimal Amount { get; set; }
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}