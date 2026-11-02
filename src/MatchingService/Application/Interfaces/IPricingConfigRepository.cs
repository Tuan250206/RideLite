using MatchingService.Domain.Models;

namespace MatchingService.Application.Interfaces;

public interface IPricingConfigRepository
{
    Task<PricingConfig> GetEffectiveAsync(DateTimeOffset quoteTimeUtc, CancellationToken cancellationToken);
}
