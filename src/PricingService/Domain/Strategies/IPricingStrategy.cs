using Pricing.Domain.Models;

namespace Pricing.Domain.Strategies;

public sealed record PricingFactors(decimal SurgeMultiplier, decimal DiscountMultiplier);

public interface IPricingStrategy
{
    string Name { get; }
    PricingFactors GetFactors(PricingConfig config);
}
