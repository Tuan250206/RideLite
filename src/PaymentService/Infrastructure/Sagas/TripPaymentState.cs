using MassTransit;

public class TripPaymentState : SagaStateMachineInstance, ISagaVersion
{
    public Guid   CorrelationId  { get; set; }   // = TripId, chìa khóa tra sổ
    public string CurrentState   { get; set; } = null!;

    // Dữ liệu từ TripCompletedEvent
    public Guid    RiderId   { get; set; }
    public string  DriverId  { get; set; } = string.Empty;
    public decimal Amount    { get; set; }
    public string  Method    { get; set; } = "WALLET";  // "WALLET" | "CARD"
    public string? Token     { get; set; }              // PaymentToken (chỉ CARD dùng)

    // Kết quả từng bước
    public Guid   PaymentId    { get; set; }             // ID bản ghi thanh toán trong DB
    public string ChargeStatus { get; set; } = string.Empty;  // "Charged" | "Pending" | "Failed"
    public string PayoutStatus { get; set; } = string.Empty;  // "SUCCESS" | "FAILED"

    public int RetryCount { get; set; }

    public int Version { get; set; }  // MongoDB dùng để tránh xung đột đồng thời
}