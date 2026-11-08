using Pricing.Domain.Models;
using Pricing.Domain.Services;
using Pricing.Domain.Strategies;
using Xunit;

namespace PricingService.Tests.Domain;

public sealed class PricingStrategyTests
{
    private static PricingConfig Config() => PricingConfig.Create(
        "cfg", 100m, 20m, 1.5m, 10m, 0.2m, 0.1m, DateTimeOffset.UtcNow);

    [Fact]
    public void Standard_uses_neutral_surge_and_discount_factors()
    {
        var factors = new StandardPricingStrategy().GetFactors(Config());
        Assert.Equal(1m, factors.SurgeMultiplier);
        Assert.Equal(1m, factors.DiscountMultiplier);
    }

    [Fact]
    public void Surge_uses_configured_multiplier_and_no_discount()
    {
        var factors = new SurgePricingStrategy().GetFactors(Config());
        Assert.Equal(1.5m, factors.SurgeMultiplier);
        Assert.Equal(1m, factors.DiscountMultiplier);
    }

    [Fact]
    public void Surge_rejects_non_positive_multiplier()
    {
        var config = PricingConfig.Create("cfg", 100m, 20m, 0m, 0m, 0m, 0m, DateTimeOffset.UtcNow);
        Assert.Throws<PricingConfigurationException>(() => new SurgePricingStrategy().GetFactors(config));
    }

    [Fact]
    public void Promo_uses_discount_fraction_and_no_surge()
    {
        var factors = new PromoPricingStrategy().GetFactors(Config());
        Assert.Equal(1m, factors.SurgeMultiplier);
        Assert.Equal(0.8m, factors.DiscountMultiplier);
    }
}
