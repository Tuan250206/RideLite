using MatchingService.Domain.Models;

namespace MatchingService.Domain.Strategies;

public sealed class SurgePricingStrategy : IPricingStrategy
{
    public string Name => "Surge";

    public PricingFactors GetFactors(PricingConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (config.SurgeMultiplier <= 0m)
            throw new PricingConfigurationException("Surge multiplier must be greater than zero for Surge strategy.");
        return new PricingFactors(config.SurgeMultiplier, 1m);
    }
}
