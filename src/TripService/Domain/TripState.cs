namespace TripService.Domain;

public abstract class TripState
{
    public abstract string Name { get; }

    public virtual TripState Accept()
        => throw new InvalidOperationException($"Không thể chấp nhận chuyến đi ở trạng thái {Name}.");

    public virtual TripState Pickup()
        => throw new InvalidOperationException($"Không thể đón khách ở trạng thái {Name}.");

    public virtual TripState Complete()
        => throw new InvalidOperationException($"Không thể hoàn thành chuyến đi ở trạng thái {Name}.");

    public virtual TripState Cancel()
        => throw new InvalidOperationException($"Không thể hủy chuyến đi ở trạng thái {Name}.");

    public virtual TripState Fail()
        => throw new InvalidOperationException($"Không thể kết thúc chuyến đi thất bại ở trạng thái {Name}.");

    // Hàm chuyển đổi từ tên string trong DB ngược lại đối tượng State tương ứng
    public static TripState FromStatusName(string statusName) => statusName switch
    {
        "Requested" => new RequestedState(),
        "Accepted" => new AcceptedState(),
        "PickedUp" => new PickedUpState(),
        "Completed" => new CompletedState(),
        "Cancelled" => new CancelledState(),
        "Failed" => new FailedState(),
        _ => new RequestedState()
    };
}

// 1. Rider gửi yêu cầu
public sealed class RequestedState : TripState
{
    public override string Name => "Requested";

    public override TripState Accept() => new AcceptedState();
    public override TripState Cancel() => new CancelledState();
    public override TripState Fail() => new FailedState();
}

// 2. Tài xế đồng ý nhận chuyến
public sealed class AcceptedState : TripState
{
    public override string Name => "Accepted";

    public override TripState Pickup() => new PickedUpState();
    public override TripState Cancel() => new CancelledState();
    public override TripState Fail() => new FailedState();
}

// 3. Tài xế đã đón khách (Đang di chuyển)
public sealed class PickedUpState : TripState
{
    public override string Name => "PickedUp";

    public override TripState Complete() => new CompletedState();
    public override TripState Cancel() => new CancelledState();
}

// 4. Đã trả khách & Hoàn thành
public sealed class CompletedState : TripState
{
    public override string Name => "Completed";
}

// 5. Chuyến đi bị hủy
public sealed class CancelledState : TripState
{
    public override string Name => "Cancelled";
}

// 6. Chuyến đi thất bại (Không tìm thấy tài xế, hoặc lỗi hệ thống)
public sealed class FailedState : TripState
{
    public override string Name => "Failed";
}