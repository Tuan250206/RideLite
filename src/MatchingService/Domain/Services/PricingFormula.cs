using MatchingService.Domain.Models;
using MatchingService.Domain.Strategies;

namespace MatchingService.Domain.Services;

public static class PricingFormula
{
    public static decimal Calculate(PricingConfig config, QuoteRequest request, PricingFactors factors)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(factors);

        return ((config.CostPerKm * request.DistanceKm
            + config.CostPerMinute * request.EstimatedTimeMinutes)
            * factors.SurgeMultiplier + config.TollFee)
            * factors.DiscountMultiplier * (1m + config.TaxRate);
    }
}
