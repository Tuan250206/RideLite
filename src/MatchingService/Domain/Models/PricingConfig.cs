using MatchingService.Domain.Models;

namespace MatchingService.Domain.Models;

public sealed record PricingConfig
{
    public string Id { get; }
    public decimal CostPerKm { get; }
    public decimal CostPerMinute { get; }
    public decimal SurgeMultiplier { get; }
    public decimal TollFee { get; }
    public decimal PromoDiscount { get; }
    public decimal TaxRate { get; }
    public DateTimeOffset EffectiveFrom { get; }

    private PricingConfig(
        string id,
        decimal costPerKm,
        decimal costPerMinute,
        decimal surgeMultiplier,
        decimal tollFee,
        decimal promoDiscount,
        decimal taxRate,
        DateTimeOffset effectiveFrom)
    {
        Id = id;
        CostPerKm = costPerKm;
        CostPerMinute = costPerMinute;
        SurgeMultiplier = surgeMultiplier;
        TollFee = tollFee;
        PromoDiscount = promoDiscount;
        TaxRate = taxRate;
        EffectiveFrom = effectiveFrom.ToUniversalTime();
    }

    public static PricingConfig Create(
        string id,
        decimal costPerKm,
        decimal costPerMinute,
        decimal surgeMultiplier,
        decimal tollFee,
        decimal promoDiscount,
        decimal taxRate,
        DateTimeOffset? effectiveFrom)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new PricingConfigurationException("Pricing config id is required.");

        RequireNonNegative(costPerKm, nameof(costPerKm));
        RequireNonNegative(costPerMinute, nameof(costPerMinute));
        RequireNonNegative(surgeMultiplier, nameof(surgeMultiplier));
        RequireNonNegative(tollFee, nameof(tollFee));

        if (promoDiscount is < 0m or > 1m)
            throw new PricingConfigurationException("Promo discount must be between 0 and 1 inclusive.");
        if (taxRate is < 0m or > 1m)
            throw new PricingConfigurationException("Tax rate must be between 0 and 1 inclusive.");
        if (effectiveFrom is null)
            throw new PricingConfigurationException("Pricing config effective_from is required.");

        return new PricingConfig(id, costPerKm, costPerMinute, surgeMultiplier,
            tollFee, promoDiscount, taxRate, effectiveFrom.Value);
    }

    private static void RequireNonNegative(decimal value, string name)
    {
        if (value < 0m)
            throw new PricingConfigurationException($"{name} must be non-negative.");
    }
}
