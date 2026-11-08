using MongoDB.Driver;
using PaymentService.Domain.Entities;
using PaymentService.Domain.Interfaces;
using PaymentService.Infrastructure.Persistence;

namespace PaymentService.Infrastructure.Repositories;

public class LedgerEntryRepository : ILedgerEntryRepository
{
    private readonly IMongoCollection<LedgerEntries> _collection;
    public LedgerEntryRepository(MongoDbContext context)
    {
        _collection = context.LedgerEntries;
    }
    public async Task AddLedgerEntryAsync(LedgerEntries entry)
    {
        await _collection.InsertOneAsync(entry);
    }
    public async Task<List<LedgerEntries>> GetByPaymentIdAsync(Guid paymentId)
    {
        return await _collection.Find(e => e.PaymentId == paymentId).ToListAsync();
    }
}