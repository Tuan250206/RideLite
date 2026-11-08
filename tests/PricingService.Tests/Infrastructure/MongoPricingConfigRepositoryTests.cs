using Pricing.Domain.Models;
using Pricing.Infrastructure.Models;
using Pricing.Infrastructure.Mapping;
using Xunit;

namespace PricingService.Tests.Infrastructure;

public sealed class MongoPricingConfigRepositoryTests
{
    [Fact]
    public void Maps_existing_snake_case_fields_and_utc_effective_timestamp()
    {
        var document = ValidDocument();
        var config = PricingConfigMapper.ToDomain(document);

        Assert.Equal("cfg-1", config.Id);
        Assert.Equal(123.45m, config.CostPerKm);
        Assert.Equal(22.5m, config.CostPerMinute);
        Assert.Equal(1.4m, config.SurgeMultiplier);
        Assert.Equal(5m, config.TollFee);
        Assert.Equal(0.15m, config.PromoDiscount);
        Assert.Equal(0.08m, config.TaxRate);
        Assert.Equal(DateTimeKind.Utc, config.EffectiveFrom.UtcDateTime.Kind);
        Assert.Equal(DateTimeOffset.Parse("2026-10-01T12:30:00Z"), config.EffectiveFrom);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Rejects_non_finite_mongo_numeric_values(double invalid)
    {
        var document = ValidDocument();
        document.CostPerKm = invalid;
        Assert.Throws<PricingConfigurationException>(() => PricingConfigMapper.ToDomain(document));
    }

    [Fact]
    public void Rejects_negative_persisted_rate()
    {
        var document = ValidDocument();
        document.CostPerMinute = -1d;
        Assert.Throws<PricingConfigurationException>(() => PricingConfigMapper.ToDomain(document));
    }

    [Fact]
    public void Rejects_double_outside_decimal_range()
    {
        var document = ValidDocument();
        document.CostPerKm = double.MaxValue;
        Assert.Throws<PricingConfigurationException>(() => PricingConfigMapper.ToDomain(document));
    }

    [Fact]
    public void Selects_latest_effective_document_not_after_quote_time_and_breaks_ties_by_id()
    {
        var quoteTime = DateTimeOffset.Parse("2026-10-12T00:00:00Z");
        var documents = new[]
        {
            ValidDocument(id: "future", effectiveFrom: quoteTime.AddSeconds(1).UtcDateTime),
            ValidDocument(id: "later", effectiveFrom: quoteTime.AddDays(-1).UtcDateTime),
            ValidDocument(id: "z", effectiveFrom: quoteTime.AddDays(-2).UtcDateTime),
            ValidDocument(id: "a", effectiveFrom: quoteTime.AddDays(-2).UtcDateTime)
        };

        var selected = PricingConfigSelection.SelectEffective(documents, quoteTime);

        Assert.Equal("later", selected!.Id);
        var exactBoundaryAndTie = PricingConfigSelection.SelectEffective(new[]
        {
            ValidDocument(id: "z", effectiveFrom: quoteTime.UtcDateTime),
            ValidDocument(id: "a", effectiveFrom: quoteTime.UtcDateTime)
        }, quoteTime);
        Assert.Equal("a", exactBoundaryAndTie!.Id);
        Assert.Null(PricingConfigSelection.SelectEffective(
            new[] { ValidDocument(effectiveFrom: quoteTime.AddSeconds(1).UtcDateTime) }, quoteTime));
    }

    private static PricingConfigDocument ValidDocument(
        string id = "cfg-1", DateTime? effectiveFrom = null) => new()
    {
        Id = id,
        CostPerKm = 123.45,
        CostPerMinute = 22.5,
        SurgeMultiplier = 1.4,
        TollFee = 5,
        PromoDiscount = 0.15,
        TaxRate = 0.08,
        EffectiveFrom = effectiveFrom ?? DateTime.SpecifyKind(DateTime.Parse("2026-10-01T12:30:00"), DateTimeKind.Utc)
    };
}
