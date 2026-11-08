namespace PaymentService.Application.Events;

// Bản sao hợp đồng event của PaymentService (bên phát).
// Namespace + tên class PHẢI trùng tuyệt đối với producer thì MassTransit
// mới bind đúng exchange "PaymentService.Application.Events:PaymentCompletedEvent".
public class PaymentCompletedEvent
{
    public Guid TripId { get; set; }
    public Guid PaymentId { get; set; }
    public Guid RiderId { get; set; }
    public string DriverId { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime PaidAt { get; set; } = DateTime.UtcNow;
}

public class PaymentFailedEvent
{
    public Guid TripId { get; set; }
    public Guid RiderId { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime FailedAt { get; set; } = DateTime.UtcNow;
}