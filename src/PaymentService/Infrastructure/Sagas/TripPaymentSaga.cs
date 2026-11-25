using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using PaymentService.Application.DTOs;
using PaymentService.Application.Events;
using PaymentService.Application.Factories;
using PaymentService.Application.Processors;
using PaymentService.Domain.Enums;
using PaymentService.Domain.Common;
using SwiftRide.Events;

namespace PaymentService.Infrastructure.Sagas;

public class TripPaymentSaga : MassTransitStateMachine<TripPaymentState>
{
    // ── 1. CÁC TRẠNG THÁI (STATES) ──────────────────────────────────────────
    public State Charging     { get; private set; } = null!;
    public State Crediting    { get; private set; } = null!;
    public State Compensating { get; private set; } = null!;
    public State Completed    { get; private set; } = null!;
    public State Failed       { get; private set; } = null!;

    // ── 2. CÁC TIN NHẮN (EVENTS) SAGA LẮNG NGHE ────────────────────────────
    public Event<TripCompletedEvent> TripCompleted     { get; private set; } = null!;
    public Event<PayoutCompletedEvent> PayoutCompleted { get; private set; } = null!;
    public Event<PayoutFailedEvent> PayoutFailed       { get; private set; } = null!;

    public TripPaymentSaga()
    {
        InstanceState(x => x.CurrentState);

        // Khóa định danh: mọi message đều gắn với TripId (CorrelationId)
        Event(() => TripCompleted, x => x.CorrelateById(m => m.Message.TripId));
        Event(() => PayoutCompleted, x => x.CorrelateById(m => m.Message.TripId));
        Event(() => PayoutFailed, x => x.CorrelateById(m => m.Message.TripId));

        // ── 3. CHẶNG 1: NHẬN CUỐC XE & CHARGE TIỀN KHÁCH ───────────────────
        Initially(
            When(TripCompleted)
                // Lưu thông tin cuốc xe vào State
                .Then(ctx =>
                {
                    ctx.Saga.Amount   = ctx.Message.FinalFare;
                    ctx.Saga.RiderId  = ctx.Message.RiderId;
                    ctx.Saga.DriverId = ctx.Message.DriverId;
                    ctx.Saga.Method   = ctx.Message.PaymentMethod ?? "WALLET";
                    ctx.Saga.Token    = ctx.Message.PaymentToken;
                })

                // Kiểm tra hợp lệ dữ liệu
                .IfElse(
                    ctx => ctx.Message.TripId == Guid.Empty || ctx.Message.FinalFare <= 0 || string.IsNullOrWhiteSpace(ctx.Message.DriverId),
                    invalid => invalid
                        .Then(ctx => ctx.Saga.ChargeStatus = "Failed")
                        .TransitionTo(Failed),
                    valid => valid
                        // Gọi trừ tiền khách (Charge)
                        .ThenAsync(async ctx =>
                        {
                            var processor = ResolveProcessor(ctx, ctx.Saga.Method);
                            var idempotencyKey = $"TRIP_PAYMENT_{ctx.Message.TripId}";

                            var request = new PaymentRequestDto(
                                TripId:       ctx.Message.TripId,
                                RiderId:      ctx.Message.RiderId,
                                DriverId:     ctx.Message.DriverId,
                                Amount:       ctx.Message.FinalFare,
                                Method:       Enum.TryParse<PaymentMethod>(ctx.Saga.Method, true, out var m)
                                                  ? m : PaymentMethod.WALLET,
                                TipAmount:    0m,
                                PaymentToken: ctx.Message.PaymentToken);

                            var charge = await processor.ChargeAsync(request, idempotencyKey);
                            ctx.Saga.PaymentId    = charge.PaymentId;
                            ctx.Saga.ChargeStatus = charge.Status.ToString();
                        })
                        .IfElse(
                            ctx => ctx.Saga.ChargeStatus == "Charged",
                            // 👉 Charge thành công: Chuyển Crediting & BẮN LỆNH Payout sang RabbitMQ
                            charged => charged
                                .TransitionTo(Crediting)
                                .PublishAsync(ctx => ctx.Init<ProcessPayoutCommand>(new
                                {
                                    TripId    = ctx.Saga.CorrelationId,
                                    PaymentId = ctx.Saga.PaymentId,
                                    Method    = ctx.Saga.Method
                                })),

                            // 👉 Charge thất bại: Dừng luôn
                            notCharged => notCharged
                            .Then(ctx => PaymentMetrics.PaymentFailed.Add(1))
                            .TransitionTo(Failed)
                        )
                )
        );

        // ── 4. CHẶNG 2: SAGA NẰM CHỜ KẾT QUẢ TỪ CONSUMER TRẢ VỀ ────────────
        During(Crediting,
            // TH1: Payout thành công -> Chốt luồng hoàn tất!
            When(PayoutCompleted)
                .Then(ctx => 
                {
                    ctx.Saga.PayoutStatus = "SUCCESS";
                    PaymentMetrics.PaymentSuccess.Add(1);
                })
                .TransitionTo(Completed),

            // TH2: Payout thất bại -> BÙ TRỪ: Hoàn tiền lại cho Rider!
            When(PayoutFailed)
                .Then(ctx => 
                {
                    ctx.Saga.PayoutStatus = "FAILED";
                    PaymentMetrics.PaymentFailed.Add(1);
                })
                .TransitionTo(Compensating) // Đổi State: Đang hoàn tiền
                .ThenAsync(async ctx =>
                {
                    // Hoàn trả lại tiền ví hoặc cổng thẻ
                    var processor = ResolveProcessor(ctx, ctx.Saga.Method);
                    await processor.CompensateChargeAsync(ctx.Saga.PaymentId);
                })
                .TransitionTo(Completed) // Đã hoàn tiền an toàn, Saga kết thúc!
        );
    }

    // ── Helper ──────────────────────────────────────────────────────────────
    private static IPaymentMethodProcessor ResolveProcessor(
        BehaviorContext<TripPaymentState> ctx, string method)
    {
        var factory = ctx.GetPayload<IServiceProvider>()
                         .GetRequiredService<IPaymentMethodProcessorFactory>();
        return factory.Create(
            Enum.TryParse<PaymentMethod>(method, true, out var m) ? m : PaymentMethod.WALLET);
    }
}