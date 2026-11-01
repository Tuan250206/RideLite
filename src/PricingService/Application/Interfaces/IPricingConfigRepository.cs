using Pricing.Domain.Models;

namespace Pricing.Application.Interfaces;

public interface IPricingConfigRepository
{
    Task<PricingConfig> GetEffectiveAsync(DateTimeOffset quoteTimeUtc, CancellationToken cancellationToken);
}
