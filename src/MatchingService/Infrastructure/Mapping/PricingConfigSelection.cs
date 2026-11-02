using MatchingService.Infrastructure.Models;

namespace MatchingService.Infrastructure.Mapping;

public static class PricingConfigSelection
{
    public static PricingConfigDocument? SelectEffective(
        IEnumerable<PricingConfigDocument> documents,
        DateTimeOffset quoteTimeUtc)
    {
        ArgumentNullException.ThrowIfNull(documents);
        var quoteTime = quoteTimeUtc.UtcDateTime;
        return documents
            .Where(document => document.EffectiveFrom <= quoteTime)
            .OrderByDescending(document => document.EffectiveFrom)
            .ThenBy(document => document.Id, StringComparer.Ordinal)
            .FirstOrDefault();
    }
}
