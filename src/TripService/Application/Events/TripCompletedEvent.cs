namespace TripService.Application.Events;
//Do TripService phát ra khi chuyến đi hoàn thành (Completed) để PaymentService trừ tiền và ghi Sổ cái (Ledger)
public class TripCompletedEvent
{
    public Guid TripId { get; set; }
    public Guid RiderId { get; set; }
    public Guid DriverId { get; set; }
    public decimal FinalFare { get; set; }
    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
}