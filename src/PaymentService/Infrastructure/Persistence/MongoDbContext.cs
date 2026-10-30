using MongoDB.Driver;
using PaymentService.Domain.Entities;

namespace PaymentService.Infrastructure.Persistence;

public class MongoDbContext
{
    private readonly IMongoDatabase _database;

    public MongoDbContext(MongoDbSettings settings)
    {
        var client = new MongoClient(settings.ConnectionString);
        _database = client.GetDatabase(settings.DatabaseName);

        ConfigureIndexes();
    }

    public IMongoCollection<Payments> Payments =>
     _database.GetCollection<Payments>("Payments");

    public IMongoCollection<PaymentAccounts> PaymentAccounts => 
        _database.GetCollection<PaymentAccounts>("PaymentAccounts");

    public IMongoCollection<LedgerEntries> LedgerEntries =>
        _database.GetCollection<LedgerEntries>("LedgerEntries");
    
    private void ConfigureIndexes()
    {
        // Tạo Unique Index cho IdempotencyKey chống thanh toán trùng
        var paymentIndexBuilder = Builders<Payments>.IndexKeys;
        var paymentIndexModel = new CreateIndexModel<Payments>(
            paymentIndexBuilder.Ascending(p => p.IdempotencyKey),
            new CreateIndexOptions { Unique = true }
        );
        Payments.Indexes.CreateOne(paymentIndexModel);
    }
}