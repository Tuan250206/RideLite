using MongoDB.Bson.Serialization.Attributes;

namespace TripService.Domain;

// BsonKnownTypes giúp MongoDB Serialize/Deserialize đúng Class con kế thừa
[BsonKnownTypes(typeof(RequestedState), typeof(AcceptedState), typeof(PickedUpState), typeof(CompletedState), typeof(CancelledState))]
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
}

// 1. Rider gửi yêu cầu
public sealed class RequestedState : TripState
{
    public override string Name => "Requested";

    public override TripState Accept() => new AcceptedState();
    public override TripState Cancel() => new CancelledState();
}

// 2. Tài xế đồng ý nhận chuyến
public sealed class AcceptedState : TripState
{
    public override string Name => "Accepted";

    public override TripState Pickup() => new PickedUpState();
    public override TripState Cancel() => new CancelledState();
}

// 3. Tài xế đã đón khách (Đang di chuyển)
public sealed class PickedUpState : TripState
{
    public override string Name => "PickedUp";

    public override TripState Complete() => new CompletedState();
}

// 4. Đã trả khách & Hoàn thành thanh toán
public sealed class CompletedState : TripState
{
    public override string Name => "Completed";
}

// 5. Chuyến đi bị hủy
public sealed class CancelledState : TripState
{
    public override string Name => "Cancelled";
}