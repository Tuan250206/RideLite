namespace PaymentService.Domain.Common;

public static class SystemConstants
{
    // Tỉ lệ phí nền tảng thu trên cước cuốc xe
    public const decimal PlatformFeeRate = 0.20m;
    // Cố định 1 ID duy nhất cho tài khoản sàn/hệ thống va He thong ben ngoai
    public static readonly Guid SystemAccountId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    public static readonly Guid SystemOwnerId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    public static readonly Guid CardGatewayAccountId = Guid.Parse("00000000-0000-0000-0000-000000000002");
}