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

    public async Task<PaymentAccounts?> GetByOwnerIdAsync(string ownerId)
    {
        return await _collection.Find(a => a.OwnerId == ownerId).FirstOrDefaultAsync();
    }

    public async Task AddPaymentAccountAsync(PaymentAccounts account)
    {
        await _collection.InsertOneAsync(account);
    }

    // Trừ tiền bằng $inc, với điều kiện số dư nằm NGAY TRONG filter của lệnh ghi.
    // Việc kiểm tra và việc trừ tiền chạy nguyên tử trên server MongoDB, nên hai
    // request song song không thể cùng đọc ra một số dư cũ rồi ghi đè lên nhau.
    public async Task<bool> TryDebitAsync(Guid accountId, decimal amount)
    {
        if (amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Số tiền trừ không được âm.");

        if (amount == 0) return true;

        var filter = Builders<PaymentAccounts>.Filter.And(
            Builders<PaymentAccounts>.Filter.Eq(a => a.AccountId, accountId),
            Builders<PaymentAccounts>.Filter.Gte(a => a.Balance, amount));

        var update = Builders<PaymentAccounts>.Update.Inc(a => a.Balance, -amount);
        var result = await _collection.UpdateOneAsync(filter, update);

        // MatchedCount == 0 nghĩa là: không có tài khoản, HOẶC số dư không đủ.
        return result.MatchedCount == 1;
    }

    // Cộng tiền bằng $inc: không đọc số dư trước nên không thể ghi đè mất
    // phần tiền mà request khác vừa cộng vào.
    public async Task<bool> CreditAsync(Guid accountId, decimal amount)
    {
        if (amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Số tiền cộng không được âm.");

        if (amount == 0) return true;

        var filter = Builders<PaymentAccounts>.Filter.Eq(a => a.AccountId, accountId);
        var update = Builders<PaymentAccounts>.Update.Inc(a => a.Balance, amount);
        var result = await _collection.UpdateOneAsync(filter, update);

        return result.MatchedCount == 1;
    }
}