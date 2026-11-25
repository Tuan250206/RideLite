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

    public async Task<bool> TryStartRefundAsync(Guid paymentId)
    {
        // Điều kiện Status = SUCCESS nằm ngay trong filter nên việc chuyển
        // SUCCESS -> REFUNDING là nguyên tử: chỉ một request đổi được.
        // Từ đây trạng thái không còn là SUCCESS nữa, nên dù request này chết
        // giữa vòng lặp thì cũng không ai vào lại vòng lặp để hoàn tiền lần hai.
        var filter = Builders<Payments>.Filter.And(
            Builders<Payments>.Filter.Eq(p => p.PaymentId, paymentId),
            Builders<Payments>.Filter.Eq(p => p.Status, "SUCCESS"));

        var update = Builders<Payments>.Update
            .Set(p => p.Status, "REFUNDING")
            .Set(p => p.UpdatedAt, DateTime.UtcNow);

        var result = await _collection.UpdateOneAsync(filter, update);

        return result.MatchedCount == 1;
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

    public async Task UpdateStatusWithEventAsync(
        Guid paymentId,
        string status,
        PendingPaymentEvent pendingEvent,
        string? gatewayTransactionId = null)
    {
        var updates = new List<UpdateDefinition<Payments>>
        {
            Builders<Payments>.Update.Set(p => p.Status, status),
            Builders<Payments>.Update.Set(p => p.UpdatedAt, DateTime.UtcNow),
            // Ghi event cùng lệnh: hoặc cả hai cùng thành công, hoặc cả hai cùng không.
            Builders<Payments>.Update.Push(p => p.PendingEvents, pendingEvent)
        };

        if (gatewayTransactionId != null)
        {
            updates.Add(Builders<Payments>.Update.Set(p => p.GatewayTransactionId, gatewayTransactionId));
        }

        await _collection.UpdateOneAsync(
            Builders<Payments>.Filter.Eq(p => p.PaymentId, paymentId),
            Builders<Payments>.Update.Combine(updates));
    }

    public async Task<List<Payments>> GetWithPendingEventsAsync(CancellationToken ct = default)
    {
        // ElemMatch rỗng = "array có ít nhất một phần tử".
        var filter = Builders<Payments>.Filter.ElemMatch(
            p => p.PendingEvents, Builders<PendingPaymentEvent>.Filter.Empty);

        return await _collection.Find(filter).Limit(100).ToListAsync(ct);
    }

    public async Task RemovePendingEventAsync(Guid paymentId, Guid eventId, CancellationToken ct = default)
    {
        await _collection.UpdateOneAsync(
            Builders<Payments>.Filter.Eq(p => p.PaymentId, paymentId),
            Builders<Payments>.Update.PullFilter(p => p.PendingEvents, e => e.EventId == eventId),
            cancellationToken: ct);
    }
    public async Task IncrementRetryCountAsync(Guid paymentId, int retryCount)
    {
        var filter = Builders<Payments>.Filter.Eq(p => p.PaymentId, paymentId);
        var update = Builders<Payments>.Update
            .Set(p => p.RetryCount, retryCount)
            .Set(p => p.UpdatedAt, DateTime.UtcNow);
        await _collection.UpdateOneAsync(filter, update);
    }
}
