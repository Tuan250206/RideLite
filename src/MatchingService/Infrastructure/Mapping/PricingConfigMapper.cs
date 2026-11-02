using MatchingService.Domain.Models;
using MatchingService.Infrastructure.Models;

namespace MatchingService.Infrastructure.Mapping;

public static class PricingConfigMapper
{
    public static PricingConfig ToDomain(PricingConfigDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.EffectiveFrom == default)
            throw new PricingConfigurationException("Pricing config effective_from is required.");

        var effectiveFrom = document.EffectiveFrom.Kind switch
        {
            DateTimeKind.Utc => new DateTimeOffset(document.EffectiveFrom),
            DateTimeKind.Local => new DateTimeOffset(document.EffectiveFrom).ToUniversalTime(),
            _ => new DateTimeOffset(DateTime.SpecifyKind(document.EffectiveFrom, DateTimeKind.Utc))
        };

        return PricingConfig.Create(
            document.Id,
            ToDecimal(document.CostPerKm, "cost_per_km"),
            ToDecimal(document.CostPerMinute, "cost_per_minute"),
            ToDecimal(document.SurgeMultiplier, "surge_multiplier"),
            ToDecimal(document.TollFee, "toll_fee"),
            ToDecimal(document.PromoDiscount, "promo_discount"),
            ToDecimal(document.TaxRate, "tax_rate"),
            effectiveFrom);
    }

    private static decimal ToDecimal(double value, string field)
    {
        if (!double.IsFinite(value) || value < 0d)
            throw new PricingConfigurationException($"Pricing config field '{field}' must be finite and non-negative.");

        try
        {
            return Convert.ToDecimal(value);
        }
        catch (OverflowException exception)
        {
            throw new PricingConfigurationException($"Pricing config field '{field}' is outside the supported decimal range.", exception);
        }
    }
}
