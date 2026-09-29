// using MassTransit;
// using TripService.Application.Events;
// using TripService.Application.Services;

// namespace TripService.Infrastructure.Consumers;

// public class NoDriverAvailableConsumer : IConsumer<NoDriverAvailableEvent>
// {
//     private readonly ILogger<NoDriverAvailableConsumer> _logger;
//     private readonly TripMongoDbService _mongoDbService;

//     public NoDriverAvailableConsumer(
//         ILogger<NoDriverAvailableConsumer> logger,
//         TripMongoDbService mongoDbService)
//     {
//         _logger = logger;
//         _mongoDbService = mongoDbService;
//     }

//     public async Task Consume(ConsumeContext<NoDriverAvailableEvent> context)
//     {
//         var message = context.Message;
//         _logger.LogInformation("============================================");
//         _logger.LogWarning("[TripService] NHẬN EVENT KHÔNG CÓ TÀI XẾ!");
//         _logger.LogWarning("Trip ID: {TripId} | Lý do: {Reason}", message.TripId, message.Reason);

//         var trip = await _mongoDbService.GetTripByIdAsync(message.TripId);
//         if (trip != null)
//         {
//             // Chuyển trạng thái chuyến đi thành Hủy do không có tài xế
//             trip.CancelTrip();
//             await _mongoDbService.UpdateTripAsync(trip);

//             _logger.LogInformation("-> [MongoDB] Đã cập nhật Trip {TripId} sang trạng thái CANCELLED!", trip.Id);
//         }

//         _logger.LogInformation("============================================");
//     }
// }