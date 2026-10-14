using Pricing.Domain.Models;
using Xunit;

namespace PricingService.Tests.Domain;

public sealed class PricingConfigTests
{
    private static PricingConfig ValidConfig(
        decimal costPerKm = 100m,
        decimal costPerMinute = 20m,
        decimal surgeMultiplier = 1.5m,
        decimal tollFee = 0m,
        decimal promoDiscount = 0.1m,
        decimal taxRate = 0.08m,
        DateTimeOffset? effectiveFrom = null) => PricingConfig.Create(
            "cfg-1", costPerKm, costPerMinute, surgeMultiplier, tollFee,
            promoDiscount, taxRate, effectiveFrom ?? DateTimeOffset.UtcNow);

    [Theory]
    [InlineData(-1, 20, 1.5, 0, 0.1, 0.08)]
    [InlineData(100, -1, 1.5, 0, 0.1, 0.08)]
    [InlineData(100, 20, 1.5, -1, 0.1, 0.08)]
    [InlineData(100, 20, -1, 0, 0.1, 0.08)]
    public void Rejects_negative_rates_multipliers_and_fees(
        double costPerKm, double costPerMinute, double surgeMultiplier,
        double tollFee, double promoDiscount, double taxRate)
    {
        Assert.Throws<PricingConfigurationException>(() => PricingConfig.Create(
            "cfg-1", (decimal)costPerKm, (decimal)costPerMinute,
            (decimal)surgeMultiplier, (decimal)tollFee,
            (decimal)promoDiscount, (decimal)taxRate, DateTimeOffset.UtcNow));
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    public void Rejects_promo_discount_outside_zero_to_one(double discount)
    {
        Assert.Throws<PricingConfigurationException>(() => ValidConfig(promoDiscount: (decimal)discount));
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    public void Rejects_tax_rate_outside_zero_to_one(double tax)
    {
        Assert.Throws<PricingConfigurationException>(() => ValidConfig(taxRate: (decimal)tax));
    }

    [Fact]
    public void Rejects_missing_effective_timestamp()
    {
        Assert.Throws<PricingConfigurationException>(() => PricingConfig.Create(
            "cfg-1", 100m, 20m, 1m, 0m, 0m, 0m, null));
    }

    [Fact]
    public void Allows_zero_toll_and_zero_surge_multiplier_until_surge_is_selected()
    {
        var config = ValidConfig(surgeMultiplier: 0m, tollFee: 0m);
        Assert.Equal(0m, config.TollFee);
        Assert.Equal(0m, config.SurgeMultiplier);
    }
}
