using MongoDB.Driver;
using PaymentService.Domain.Entities;
using PaymentService.Domain.Interfaces;
using PaymentService.Infrastructure.Persistence;

namespace PaymentService.Infrastructure.Repositories;

public class PaymentAccountRepository : IPaymentAccountRepository
{
    private readonly IMongoCollection<PaymentAccounts> _collection;
    public PaymentAccountRepository(MongoDbContext context)
    {
        _collection = context.PaymentAccounts;
    }
    public async Task<PaymentAccounts?> GetByIdAsync(Guid accountId)
    {
        return await _collection.Find(a => a.AccountId == accountId).FirstOrDefaultAsync();
    }

    public async Task<PaymentAccounts?> GetByOwnerIdAsync(Guid ownerId)
    {
        return await _collection.Find(a => a.OwnerId == ownerId).FirstOrDefaultAsync();
    }

    public async Task AddPaymentAccountAsync(PaymentAccounts account)
    {
        await _collection.InsertOneAsync(account);
    }

    public async Task UpdateBalanceAsync(Guid accountId, decimal newBalance)
    {
        var filter = Builders<PaymentAccounts>.Filter.Eq(a => a.AccountId, accountId);
        var update = Builders<PaymentAccounts>.Update.Set(a => a.Balance, newBalance);
        var result = await _collection.UpdateOneAsync(filter, update);

        if (result.MatchedCount == 0)
        {
            throw new KeyNotFoundException($"Không tìm thấy tài khoản thanh toán {accountId} để cập nhật số dư.");
        }
    }
}