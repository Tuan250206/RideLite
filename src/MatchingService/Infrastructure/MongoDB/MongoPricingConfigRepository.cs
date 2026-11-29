using MongoDB.Driver;
using MatchingService.Application.Interfaces;
using MatchingService.Domain.Models;
using MatchingService.Infrastructure.Mapping;
using MatchingService.Infrastructure.Models;

namespace MatchingService.Infrastructure.Repositories;

public sealed class MongoPricingConfigRepository : IPricingConfigRepository
{
    private readonly IMongoCollection<PricingConfigDocument> _collection;
    private readonly TimeSpan _timeout;

    public MongoPricingConfigRepository(IMongoDatabase database, string collectionName, TimeSpan? timeout = null)
    {
        ArgumentNullException.ThrowIfNull(database);
        if (string.IsNullOrWhiteSpace(collectionName))
            throw new ArgumentException("Pricing collection name is required.", nameof(collectionName));
        _collection = database.GetCollection<PricingConfigDocument>(collectionName);
        _timeout = timeout ?? TimeSpan.FromSeconds(5);
        if (_timeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(timeout));
    }

    public async Task<PricingConfig> GetEffectiveAsync(DateTimeOffset quoteTimeUtc, CancellationToken cancellationToken)
    {
        var filter = Builders<PricingConfigDocument>.Filter.Lte(
            document => document.EffectiveFrom, quoteTimeUtc.UtcDateTime);
        var sort = Builders<PricingConfigDocument>.Sort
            .Descending(document => document.EffectiveFrom)
            .Ascending(document => document.Id);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(_timeout);
        PricingConfigDocument? document;
        try
        {
            document = await _collection.Find(filter).Sort(sort).FirstOrDefaultAsync(deadline.Token);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested && deadline.IsCancellationRequested)
        {
            throw new TimeoutException("Pricing configuration lookup exceeded its deadline.", ex);
        }
        cancellationToken.ThrowIfCancellationRequested();
        if (document is null)
            throw new PricingConfigurationException("No active pricing configuration is available.");
        return PricingConfigMapper.ToDomain(document);
    }
}
