namespace PaymentService.Domain.Entities;

public class PaymentAccounts
{
    public Guid AccountId { get; set; } = Guid.NewGuid();
    // ID người sở hữu ví là khóa ngoại trỏ sang service khác (rider_id, driver_id
    // hoặc system_id), nên phải lưu dạng chuỗi: PaymentService không có quyền quyết
    // định kiểu ID của bên kia, và MatchingService sinh DriverId dạng chuỗi tự do
    // (ví dụ "DRIVER_Q5_01") chứ không phải GUID.
    public string OwnerId { get; set; } = string.Empty;
    public string AccountType { get; set; } = string.Empty; // RIDER, DRIVER, SYSTEM
    public decimal Balance { get; set; }
    public string Currency { get; set; } = "VND";
}