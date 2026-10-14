using Pricing.Domain.Models;
using Pricing.Domain.Services;
using Pricing.Domain.Strategies;
using Xunit;

namespace PricingService.Tests.Domain;

public sealed class PricingFormulaTests
{
    [Fact]
    public void Applies_formula_in_required_order_with_surge_discount_tax_and_toll()
    {
        var config = PricingConfig.Create("cfg", 100m, 20m, 1.5m, 10m, 0.2m, 0.1m, DateTimeOffset.UtcNow);
        var request = new QuoteRequest(2m, 3m);
        var factors = new PricingFactors(1.5m, 0.8m);

        var amount = PricingFormula.Calculate(config, request, factors);

        // ((100*2 + 20*3)*1.5 + 10)*0.8*(1+0.1) = 352
        Assert.Equal(352m, amount);
    }

    [Fact]
    public void Does_not_round_intermediate_distance_time_or_tax_components()
    {
        var config = PricingConfig.Create("cfg", 0.333m, 0.333m, 1m, 0m, 0m, 0m, DateTimeOffset.UtcNow);
        var request = new QuoteRequest(1m, 1m);
        var amount = PricingFormula.Calculate(config, request, new PricingFactors(1m, 1m));
        Assert.Equal(0.666m, amount);
        Assert.Equal(0.67m, new RoundingPolicy(2, MidpointRounding.AwayFromZero).Round(amount));
    }
}
