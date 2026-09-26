using MatchingService.Models;
using MongoDB.Driver;

namespace MatchingService.Services;

public class MongoDbService
{
    private readonly IMongoCollection<Driver> _driversCollection;

    public MongoDbService(IConfiguration configuration)
    {
        // Lấy chuỗi kết nối từ appsettings.json
        var connectionString = configuration.GetConnectionString("MongoDb") 
            ?? "mongodb://localhost:27017";
        var client = new MongoClient(connectionString);
        var database = client.GetDatabase("SwiftRideMatching");

        _driversCollection = database.GetCollection<Driver>("Drivers");
    }

    // 1. Lấy DUY NHẤT 1 tài xế đang RẢNH (IsAvailable == true) để ghép chuyến
    public async Task<Driver?> GetAvailableDriverAsync()
        => await _driversCollection.Find(d => d.IsAvailable).FirstOrDefaultAsync();

    // 2. Lấy danh sách tất cả tài xế đang rảnh
    public async Task<List<Driver>> GetAvailableDriversAsync() 
        => await _driversCollection.Find(d => d.IsAvailable).ToListAsync();

    // 3. Thêm tài xế mới
    public async Task CreateDriverAsync(Driver driver) 
        => await _driversCollection.InsertOneAsync(driver);

    // 4. Cập nhật trạng thái IsAvailable
    public async Task UpdateDriverAvailabilityAsync(string driverId, bool isAvailable)
    {
        var filter = Builders<Driver>.Filter.Eq(x => x.DriverId, driverId);
        var update = Builders<Driver>.Update.Set(x => x.IsAvailable, isAvailable);
        await _driversCollection.UpdateOneAsync(filter, update);
    }
}