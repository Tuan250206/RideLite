namespace SwiftRide.Events;

public class TripCreatedEvent
{
    public Guid TripId { get; set; }
    public string RiderId { get; set; } = string.Empty;
    public string PickupLocation { get; set; } = string.Empty;
    public string DropoffLocation { get; set; } = string.Empty;
    public string PickupAddress { get; set; } = string.Empty;
    public string DropoffAddress { get; set; } = string.Empty;
}

public class DriverMatchedEvent
{
    public Guid TripId { get; set; }
    public string RiderId { get; set; } = string.Empty;
    public string DriverId { get; set; } = string.Empty;
    public string DriverName { get; set; } = string.Empty;
}

public class NoDriverAvailableEvent
{
    public Guid TripId { get; set; }
    public string RiderId { get; set; } = string.Empty;
    public string Reason { get; set; } = "Không tìm thấy tài xế khả dụng xung quanh.";
}

public class TripCompletedEvent
{
    public Guid TripId { get; set; }
    public string RiderId { get; set; } = string.Empty;
    public string DriverId { get; set; } = string.Empty;
}

public class PaymentSettledEvent
{
    public Guid TripId { get; set; }
    public string RiderId { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public bool IsSuccess { get; set; }
}
