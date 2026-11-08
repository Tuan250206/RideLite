using MatchingService.Application.Interfaces;
using MatchingService.Domain;
using Matching.Domain;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.GeoJsonObjectModel;
using System.Text.RegularExpressions;

namespace MatchingService.Infrastructure.MongoDB;

public class MongoDbSettings
{
    public string ConnectionString { get; set; } = string.Empty;
    public string DatabaseName { get; set; } = string.Empty;
    public string DriversCollection { get; set; } = "drivers";
}

public class MongoDriverRepository : IDriverRepository
{
    private readonly IMongoCollection<Driver> _drivers;

    public MongoDriverRepository(IOptions<MongoDbSettings> settings)
    {
        var client = new MongoClient(settings.Value.ConnectionString);
        var database = client.GetDatabase(settings.Value.DatabaseName);

        _drivers = database.GetCollection<Driver>(
            settings.Value.DriversCollection);

        // Tạo Geo2DSphere index cho Location
        CreateGeoIndex();
    }

    // =========================================================
    // Tạo MongoDB Geo2DSphere Index
    // =========================================================
    private void CreateGeoIndex()
    {
        var indexKeys =
            Builders<Driver>.IndexKeys.Geo2DSphere(d => d.Location);

        var indexModel = new CreateIndexModel<Driver>(indexKeys);

        _drivers.Indexes.CreateOne(indexModel);
    }

    // =========================================================
    // Tìm tài xế GẦN NHẤT đang rảnh
    // =========================================================
    // Method này giữ nguyên để các API hiện tại tiếp tục hoạt động.
    public async Task<Driver?> FindNearestDriverAsync(
        double latitude,
        double longitude,
        VehicleType vehicleType,
        double maxDistanceMeters = 5000)
    {
        return await FindNearestDriverAsync(
            latitude,
            longitude,
            vehicleType,
            Array.Empty<string>(),
            maxDistanceMeters);
    }

    // =========================================================
    // Tìm tài xế GẦN NHẤT nhưng LOẠI các driver đã thử
    // =========================================================
    public async Task<Driver?> FindNearestDriverAsync(
        double latitude,
        double longitude,
        VehicleType vehicleType,
        IEnumerable<string> excludedDriverIds,
        double maxDistanceMeters = 5000)
    {
        // MongoDB GeoJSON dùng thứ tự:
        // [longitude, latitude]
        var point =
            new GeoJsonPoint<GeoJson2DGeographicCoordinates>(
                new GeoJson2DGeographicCoordinates(
                    longitude,
                    latitude));

        var filters = new List<FilterDefinition<Driver>>
        {
            // Chỉ lấy tài xế đang AVAILABLE
            Builders<Driver>.Filter.Eq(
                d => d.IsAvailable,
                true),

            Builders<Driver>.Filter.Regex(
                d => d.VehicleType,
                new BsonRegularExpression(
                    $"^{Regex.Escape(vehicleType.ToString())}$",
                    "i")),

            // Chỉ lấy tài xế trong bán kính cho phép
            Builders<Driver>.Filter.NearSphere(
                d => d.Location,
                point,
                maxDistanceMeters)
        };

        // Danh sách driver đã reject / đã thử
        var excludedIds = excludedDriverIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct()
            .ToList();

        // Nếu có driver cần loại bỏ
        if (excludedIds.Count > 0)
        {
            filters.Add(
                Builders<Driver>.Filter.Nin(
                    d => d.DriverId,
                    excludedIds));
        }

        var filter = Builders<Driver>.Filter.And(filters);

        return await _drivers
            .Find(filter)
            .FirstOrDefaultAsync();
    }

    // =========================================================
    // Lấy tất cả tài xế đang AVAILABLE
    // =========================================================
    public async Task<List<Driver>> GetAvailableDriversAsync()
    {
        return await _drivers
            .Find(d => d.IsAvailable)
            .ToListAsync();
    }

    public async Task<Driver?> GetDriverByIdAsync(string driverId)
    {
        return await _drivers
            .Find(d => d.DriverId == driverId)
            .FirstOrDefaultAsync();
    }

    // =========================================================
    // Cập nhật trạng thái tài xế
    // AVAILABLE <-> BUSY
    // =========================================================
    public async Task UpdateDriverAvailabilityAsync(
        string driverId,
        bool isAvailable)
    {
        var filter =
            Builders<Driver>.Filter.Eq(
                d => d.DriverId,
                driverId);

        var update =
            Builders<Driver>.Update
                .Set(d => d.IsAvailable, isAvailable)
                .Set(d => d.LastUpdated, DateTime.UtcNow);

        await _drivers.UpdateOneAsync(filter, update);
    }

    // =========================================================
    // Thêm tài xế
    // =========================================================
    public async Task CreateDriverAsync(Driver driver)
    {
        if (string.IsNullOrEmpty(driver.DriverId))
        {
            driver.DriverId = Guid.NewGuid().ToString();
        }

        driver.LastUpdated = DateTime.UtcNow;

        await _drivers.InsertOneAsync(driver);
    }

    // =========================================================
    // Cập nhật vị trí tài xế
    // =========================================================
    public async Task UpdateDriverLocationAsync(
        string driverId,
        double latitude,
        double longitude)
    {
        var point =
            new GeoJsonPoint<GeoJson2DGeographicCoordinates>(
                new GeoJson2DGeographicCoordinates(
                    longitude,
                    latitude));

        var filter =
            Builders<Driver>.Filter.Eq(
                d => d.DriverId,
                driverId);

        var update =
            Builders<Driver>.Update
                .Set(d => d.Location, point)
                .Set(d => d.LastUpdated, DateTime.UtcNow);

        await _drivers.UpdateOneAsync(filter, update);
    }

    public async Task<Driver?> FindByDriverIdAsync(string driverId)
    {
        return await _drivers
            .Find(d => d.DriverId == driverId)
            .FirstOrDefaultAsync();
    }
    public async Task<List<Driver>> GetAllDriversAsync()
    {
        return await _drivers
            .Find(Builders<Driver>.Filter.Empty)
            .ToListAsync();
    }
}