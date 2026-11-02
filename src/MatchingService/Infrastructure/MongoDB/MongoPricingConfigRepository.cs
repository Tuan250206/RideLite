using MongoDB.Driver;
using MatchingService.Application.Interfaces;
using MatchingService.Domain.Models;
using MatchingService.Infrastructure.Mapping;
using MatchingService.Infrastructure.Models;

namespace MatchingService.Infrastructure.Repositories;

public sealed class MongoPricingConfigRepository : IPricingConfigRepository
{
    private readonly IMongoCollection<PricingConfigDocument> _collection;

    public MongoPricingConfigRepository(IMongoDatabase database, string collectionName)
    {
        ArgumentNullException.ThrowIfNull(database);
        if (string.IsNullOrWhiteSpace(collectionName))
            throw new ArgumentException("Pricing collection name is required.", nameof(collectionName));
        _collection = database.GetCollection<PricingConfigDocument>(collectionName);
    }

    public async Task<PricingConfig> GetEffectiveAsync(DateTimeOffset quoteTimeUtc, CancellationToken cancellationToken)
    {
        var filter = Builders<PricingConfigDocument>.Filter.Lte(
            document => document.EffectiveFrom, quoteTimeUtc.UtcDateTime);
        var sort = Builders<PricingConfigDocument>.Sort
            .Descending(document => document.EffectiveFrom)
            .Ascending(document => document.Id);
        var document = await _collection.Find(filter).Sort(sort).FirstOrDefaultAsync(cancellationToken);
        if (document is null)
            throw new PricingConfigurationException("No active pricing configuration is available.");
        return PricingConfigMapper.ToDomain(document);
    }
}
