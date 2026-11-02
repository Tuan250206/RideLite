using MatchingService.Domain.Strategies;

namespace MatchingService.Application.Interfaces;

public interface IPricingStrategyResolver
{
    IPricingStrategy Resolve(string strategyName);
}
