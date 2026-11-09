using System.Text.Json.Serialization;

namespace TripService.Domain;

public class Trip
{
    // Khóa chính và Khóa ngoại (Khớp kiểu UUID/Guid trong ERD)
    public Guid TripId { get; private set; }
    public Guid RiderId { get; private set; }
    public string? DriverId { get; private set; }

    // Thông tin địa điểm & Tọa độ GPS (Khớp decimal(9,6) và varchar(255) trong ERD)
    public string PickupAddress { get; private set; } = string.Empty;
    public string DropoffAddress { get; private set; } = string.Empty;
    public decimal PickupLat { get; private set; }
    public decimal PickupLng { get; private set; }
    public decimal DropoffLat { get; private set; }
    public decimal DropoffLng { get; private set; }

    // Loại phương tiện (Dùng Enum, không gán mặc định)
    public VehicleType VehicleType { get; private set; }

    // Thông tin định giá & khoảng cách (Khớp ERD)
    public decimal Distance { get; private set; }
    public decimal EstimatedTime { get; private set; }
    public decimal FinalFare { get; private set; }
    public int RetryCount { get; private set; } = 0;
    public string PaymentMethod { get; private set; } = "WALLET";
    public string? PaymentToken { get; private set; }
    public bool PaymentMethodSelected { get; private set; }

    // Các trường bổ sung quản lý kết thúc/hủy chuyến (Khớp ERD)
    public string? CancellationReason { get; private set; }
    public int? Rating { get; private set; }

    // Các mốc thời gian (Khớp ERD)
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; private set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; private set; }

    // Quản lý trạng thái thông qua State Pattern
    [JsonIgnore]
    public TripState State { get; private set; } = new RequestedState();

    // Trường Status dạng string để EF Core lưu trực tiếp vào CSDL (varchar(30))
    public string Status 
    { 
        get => State.Name; 
        private set => State = TripState.FromStatusName(value); 
    }

    // Constructor rỗng bắt buộc cho EF Core
    private Trip() { }

    // Constructor khởi tạo chuyến đi mới (Yêu cầu truyền đủ thông tin Rider chọn)
    public Trip(
        Guid riderId, 
        string pickupAddress, 
        string dropoffAddress, 
        decimal pickupLat, 
        decimal pickupLng, 
        decimal dropoffLat, 
        decimal dropoffLng, 
        VehicleType vehicleType, // Rider chọn loại xe (Bike / Car4 / Car7)
        decimal distance,
        decimal estimatedTime,
        decimal finalFare,
        string paymentMethod = "WALLET",
        string? paymentToken = null)
    {
        TripId = Guid.NewGuid();
        RiderId = riderId;
        PickupAddress = pickupAddress;
        DropoffAddress = dropoffAddress;
        PickupLat = pickupLat;
        PickupLng = pickupLng;
        DropoffLat = dropoffLat;
        DropoffLng = dropoffLng;
        VehicleType = vehicleType;
        Distance = distance;
        EstimatedTime = estimatedTime;
        FinalFare = finalFare;
        PaymentMethod = paymentMethod;
        PaymentToken = paymentToken;
        State = new RequestedState();
        CreatedAt = DateTime.UtcNow;
        UpdatedAt = DateTime.UtcNow;
    }

    // --- CÁC HÀM CHUYỂN TRẠNG THÁI ---

    public void AssignDriver(string driverId)
    {
        DriverId = driverId;
        UpdatedAt = DateTime.UtcNow;
    }

    public void ClearDriverAssignment()
    {
        DriverId = null;
        UpdatedAt = DateTime.UtcNow;
    }

    public void SelectPaymentMethod(string paymentMethod, string? paymentToken)
    {
        if (Status != "Requested")
            throw new InvalidOperationException("Chỉ có thể chọn phương thức thanh toán khi chuyến đang ở trạng thái Requested.");

        if (!string.Equals(paymentMethod, "WALLET", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(paymentMethod, "CARD", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("PaymentMethod phải là WALLET hoặc CARD.");

        if (string.Equals(paymentMethod, "CARD", StringComparison.OrdinalIgnoreCase) &&
            string.IsNullOrWhiteSpace(paymentToken))
            throw new ArgumentException("PaymentToken bắt buộc khi thanh toán bằng CARD.");

        PaymentMethod = paymentMethod.ToUpperInvariant();
        PaymentToken = string.Equals(PaymentMethod, "CARD", StringComparison.Ordinal)
            ? paymentToken
            : null;
        PaymentMethodSelected = true;
        UpdatedAt = DateTime.UtcNow;
    }

    public void AcceptTrip(string driverId)
    {
        State = State.Accept();
        AssignDriver(driverId);
    }

    public void PickupRider()
    {
        State = State.Pickup();
        UpdatedAt = DateTime.UtcNow;
    }

    public void CompleteTrip(int? rating = null)
    {
        State = State.Complete();
        CompletedAt = DateTime.UtcNow;
        UpdatedAt = DateTime.UtcNow;
        if (rating.HasValue) Rating = rating;
    }

    public void CancelTrip(string? reason = null)
    {
        State = State.Cancel();
        CancellationReason = reason;
        UpdatedAt = DateTime.UtcNow;
    }

    public void FailTrip(string reason)
    {
        State = State.Fail();
        CancellationReason = reason;
        UpdatedAt = DateTime.UtcNow;
    }

    public void IncrementRetryCount()
    {
        RetryCount++;
        UpdatedAt = DateTime.UtcNow;
    }

    public void UpdatePricing(decimal distance, decimal estimatedTime, decimal finalFare)
    {
        Distance = distance;
        EstimatedTime = estimatedTime;
        FinalFare = finalFare;
        UpdatedAt = DateTime.UtcNow;
    }

    public void RateTrip(int rating)
    {
        if (rating < 1 || rating > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(rating), "Số sao đánh giá phải từ 1 đến 5.");
        }

        // Kiểm tra chuyến đi đã ở trạng thái Completed chưa
        if (Status != "Completed")
        {
            throw new InvalidOperationException("Chỉ có thể đánh giá chuyến đi đã hoàn thành.");
        }

        Rating = rating;
        UpdatedAt = DateTime.UtcNow;
    }
}