namespace TripService.Domain;

// Lớp cơ sở đại diện cho trạng thái chuyến đi (State Pattern)
public abstract class TripState
{
    public abstract string Name { get; }
    public abstract TripState Accept();
    public abstract TripState Complete();
}

// 1. Trạng thái Vừa đặt xe
public sealed class RequestedState : TripState
{
    public override string Name => "Requested";

    public override TripState Accept() => new AcceptedState();

    public override TripState Complete()
        => throw new InvalidOperationException("Chuyến đi chưa được tài xế nhận, không thể hoàn thành!");
}

// 2. Trạng thái Tài xế đã nhận
public sealed class AcceptedState : TripState
{
    public override string Name => "Accepted";

    public override TripState Accept()
        => throw new InvalidOperationException("Chuyến đi đã được tài xế khác nhận rồi!");

    public override TripState Complete() => new CompletedState();
}

// 3. Trạng thái Hoàn thành
public sealed class CompletedState : TripState
{
    public override string Name => "Completed";

    public override TripState Accept() => this;
    public override TripState Complete() => this;
}