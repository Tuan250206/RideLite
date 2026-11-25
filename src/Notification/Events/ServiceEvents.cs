// Contracts mirror events published by other services. MassTransit routes by
// namespace + type name, so these namespaces must match the publishers exactly.
namespace TripService.Application.Events
{
    public class TripCompletedEvent
    {
        public Guid TripId { get; set; }
        public Guid RiderId { get; set; }
        public string DriverId { get; set; } = string.Empty;
        public decimal FinalFare { get; set; }
        public DateTime CompletedAt { get; set; }
    }
}

namespace PaymentService.Application.Events
{
    public class PaymentRefundedEvent
    {
        public Guid TripId { get; set; }
        public Guid PaymentId { get; set; }
        public Guid RiderId { get; set; }
        public string DriverId { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public DateTime RefundedAt { get; set; }
    }
}
