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

    public async Task<bool> TryClaimPaymentAsync(Payments payment)
    {
        try
        {
            await _collection.InsertOneAsync(payment);
            return true;
        }
        catch (MongoWriteException ex)
            when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            // Đã có bản ghi cùng IdempotencyKey -> có request khác đang xử lý
            return false;
        }
    }

    public async Task<bool> TryReclaimFailedAsync(Guid paymentId)
    {
        // Điều kiện Status = FAILED nằm ngay trong filter nên việc chuyển
        // FAILED -> PENDING là nguyên tử: chỉ một request đổi được.
        var filter = Builders<Payments>.Filter.And(
            Builders<Payments>.Filter.Eq(p => p.PaymentId, paymentId),
            Builders<Payments>.Filter.Eq(p => p.Status, "FAILED"));

        var update = Builders<Payments>.Update.Set(p => p.Status, "PENDING");

        var result = await _collection.UpdateOneAsync(filter, update);

        return result.ModifiedCount == 1;
    }

    public async Task UpdateGatewayResultAsync(
        Guid paymentId,
        string status,
        string? gatewayTransactionId)
    {
        var filter = Builders<Payments>.Filter.Eq(p => p.PaymentId, paymentId);
        var update = Builders<Payments>.Update
            .Set(p => p.Status, status)
            .Set(p => p.GatewayTransactionId, gatewayTransactionId);
        await _collection.UpdateOneAsync(filter, update);
    }
}
