using Pricing.Domain.Strategies;

namespace Pricing.Application.Interfaces;

public interface IPricingStrategyResolver
{
    IPricingStrategy Resolve(string strategyName);
}
