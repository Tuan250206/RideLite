using Pricing.Domain.Strategies;
using Pricing.Domain.Models;
using Pricing.Application.Services;
using Xunit;

namespace PricingService.Tests.Application;

public sealed class StrategyResolverTests
{
    [Theory]
    [InlineData("Standard")]
    [InlineData("standard")]
    [InlineData("Surge")]
    [InlineData("Promo")]
    public void Resolves_strategy_name_case_insensitively(string name)
    {
        var resolver = new PricingStrategyResolver(new IPricingStrategy[]
        {
            new StandardPricingStrategy(), new SurgePricingStrategy(), new PromoPricingStrategy()
        });
        Assert.Equal(name, resolver.Resolve(name).Name, ignoreCase: true);
    }

    [Fact]
    public void Unknown_strategy_is_a_controlled_configuration_error()
    {
        var resolver = new PricingStrategyResolver(new IPricingStrategy[] { new StandardPricingStrategy() });
        Assert.Throws<PricingConfigurationException>(() => resolver.Resolve("Dynamic"));
    }

    [Fact]
    public void A_quote_resolves_one_strategy_instead_of_composing_surge_and_promo()
    {
        var resolver = new PricingStrategyResolver(new IPricingStrategy[]
        {
            new StandardPricingStrategy(), new SurgePricingStrategy(), new PromoPricingStrategy()
        });
        var selected = resolver.Resolve("Promo");
        var config = PricingConfig.Create("cfg", 100m, 20m, 2m, 0m, 0.25m, 0m, DateTimeOffset.UtcNow);
        var factors = selected.GetFactors(config);
        Assert.Equal(1m, factors.SurgeMultiplier);
        Assert.Equal(0.75m, factors.DiscountMultiplier);
    }
}
