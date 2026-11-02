using MatchingService.Domain.Models;

namespace MatchingService.Domain.Strategies;

public sealed class StandardPricingStrategy : IPricingStrategy
{
    public string Name => "Standard";

    public PricingFactors GetFactors(PricingConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return new PricingFactors(1m, 1m);
    }
}
