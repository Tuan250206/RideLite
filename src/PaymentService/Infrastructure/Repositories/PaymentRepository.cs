using MongoDB.Driver;
using PaymentService.Domain.Entities;
using PaymentService.Domain.Interfaces;
using PaymentService.Infrastructure.Persistence;

namespace PaymentService.Infrastructure.Repositories;

public class PaymentRepository : IPaymentRepository
{
    private readonly IMongoCollection<Payments> _collection;

    public PaymentRepository(MongoDbContext context)
    {
        _collection = context.Payments;
    }

    public async Task<Payments?> GetByIdAsync(Guid paymentId)
    {
        return await _collection.Find(p => p.PaymentId == paymentId).FirstOrDefaultAsync();
    }

    public async Task<Payments?> GetByIdempotencyKeyAsync(string idempotencyKey)
    {
        return await _collection.Find(p => p.IdempotencyKey == idempotencyKey).FirstOrDefaultAsync();
    }

    public async Task AddPaymentAsync(Payments payment)
    {
        await _collection.InsertOneAsync(payment);
    }

    public async Task UpdateStatusAsync(Guid paymentId, string status)
    {
        var filter = Builders<Payments>.Filter.Eq(p => p.PaymentId, paymentId);
        var update = Builders<Payments>.Update.Set(p => p.Status, status);
        await _collection.UpdateOneAsync(filter, update); 
    }
}
