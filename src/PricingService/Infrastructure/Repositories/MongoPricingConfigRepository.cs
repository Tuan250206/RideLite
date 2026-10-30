using MongoDB.Driver;
using Pricing.Application.Interfaces;
using Pricing.Domain.Models;
using Pricing.Infrastructure.Mapping;
using Pricing.Infrastructure.Models;

namespace Pricing.Infrastructure.Repositories;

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
