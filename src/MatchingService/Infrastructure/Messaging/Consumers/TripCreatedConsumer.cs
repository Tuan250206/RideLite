using MassTransit;
using MatchingService.Application.Interfaces;
using MatchingService.Application.Services;
using MatchingService.Domain.Models;
using Microsoft.Extensions.Logging;
using SwiftRide.Events;

namespace MatchingService.Infrastructure.Messaging.Consumers;

public class TripCreatedConsumer : IConsumer<TripCreatedEvent>
{
    private readonly IDriverRepository _driverRepository;
    private readonly QuotePricingService _quotePricingService;
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ILogger<TripCreatedConsumer> _logger;

    public TripCreatedConsumer(
        IDriverRepository driverRepository,
        QuotePricingService quotePricingService,
        IPublishEndpoint publishEndpoint,
        ILogger<TripCreatedConsumer> logger)
    {
        _driverRepository = driverRepository;
        _quotePricingService = quotePricingService;
        _publishEndpoint = publishEndpoint;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<TripCreatedEvent> context)
    {
        var message = context.Message;

        _logger.LogInformation("============================================");
        _logger.LogInformation(
            "[MatchingService] Xử lý TripCreatedEvent | TripId: {TripId} | Pickup: ({Lat}, {Lng})",
            message.TripId, message.PickupLat, message.PickupLng);

        // 1. Tính khoảng cách (km) và thời gian ước tính (phút) dựa trên tọa độ GPS
        double distanceKm = CalculateDistanceKm(
            (double)message.PickupLat, (double)message.PickupLng,
            (double)message.DropoffLat, (double)message.DropoffLng);

        // Giả định tốc độ trung bình trong thành phố khoảng 25 km/h để suy ra số phút di chuyển
        double estimatedMinutes = (distanceKm / 25.0) * 60.0;
        if (estimatedMinutes < 2.0) estimatedMinutes = 2.0; // Tối thiểu 2 phút

        // 2. TÍNH GIÁ CƯỚC TỰ ĐỘNG
        decimal finalFare = 0;
        try
        {
            var quoteRequest = new QuoteRequest(
                distanceKm: (decimal)distanceKm,
                estimatedTimeMinutes: (decimal)estimatedMinutes
            );

            var quoteResult = await _quotePricingService.QuoteAsync(quoteRequest, context.CancellationToken);
            finalFare = quoteResult.QuotedFare; // Lưu kết quả giá cước vào biến ngoài scope
            
            _logger.LogInformation(
                "-> [Pricing] Tính giá thành công cho Trip {TripId}: {QuotedFare} VNĐ (Khoảng cách: {Dist:F2} km, Thời gian: {Time:F1} phút)",
                message.TripId, finalFare, distanceKm, estimatedMinutes);
        }
        catch (Exception ex)
        {
            _logger.LogError("-> [Pricing] Lỗi khi tính giá cước cho Trip {TripId}: {Error}", message.TripId, ex.Message);
        }

        // 3. Tìm tài xế GẦN NHẤT đang rảnh
        var driver = await _driverRepository.FindNearestDriverAsync(
            (double)message.PickupLat,
            (double)message.PickupLng,
            message.VehicleType);

        if (driver is not null)
        {
            await _driverRepository.UpdateDriverAvailabilityAsync(driver.DriverId, false);

            _logger.LogInformation(
                "-> Tìm thấy tài xế gần nhất: {DriverName} ({DriverId})",
                driver.FullName, driver.DriverId);

            // Gửi event kèm theo khoảng cách, thời gian và giá cước đã tính toán về cho TripService
            await _publishEndpoint.Publish(new DriverMatchedEvent
            {
                TripId = message.TripId,
                RiderId = message.RiderId.ToString(),
                DriverId = driver.DriverId,
                DriverName = driver.FullName,
                Distance = (decimal)distanceKm,
                EstimatedTime = (decimal)estimatedMinutes,
                FinalFare = finalFare
            });
        }
        else
        {
            _logger.LogWarning("-> [WARNING] Không tìm thấy tài xế rảnh gần điểm đón!");

            // Gửi event không tìm thấy tài xế nhưng VẪN KÈM THEO giá cước để lưu lịch sử chuyến đi
            await _publishEndpoint.Publish(new NoDriverAvailableEvent
            {
                TripId = message.TripId,
                RiderId = message.RiderId.ToString(),
                Distance = (decimal)distanceKm,
                EstimatedTime = (decimal)estimatedMinutes,
                FinalFare = finalFare
            });
        }

        _logger.LogInformation("============================================");
    }

    // Hàm phụ trợ tính khoảng cách đường chim bay (Haversine formula) giữa 2 tọa độ GPS
    private double CalculateDistanceKm(double lat1, double lon1, double lat2, double lon2)
    {
        var dLat = ToRadians(lat2 - lat1);
        var dLon = ToRadians(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2)) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return 6371.0 * c; // Bán kính trái đất tính bằng km
    }

    private double ToRadians(double angle) => angle * Math.PI / 180.0;
}