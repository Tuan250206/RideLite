using Pricing.Domain.Models;

namespace Pricing.Domain.Strategies;

public sealed class PromoPricingStrategy : IPricingStrategy
{
    public string Name => "Promo";

    public PricingFactors GetFactors(PricingConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return new PricingFactors(1m, 1m - config.PromoDiscount);
    }
}
