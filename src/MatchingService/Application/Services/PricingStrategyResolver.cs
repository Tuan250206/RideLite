using MatchingService.Application.Interfaces;
using MatchingService.Domain.Models;
using MatchingService.Domain.Strategies;

namespace MatchingService.Application.Services;

public sealed class PricingStrategyResolver : IPricingStrategyResolver
{
    private readonly IReadOnlyDictionary<string, IPricingStrategy> _strategies;

    public PricingStrategyResolver(IEnumerable<IPricingStrategy> strategies)
    {
        ArgumentNullException.ThrowIfNull(strategies);
        _strategies = strategies.ToDictionary(strategy => strategy.Name, StringComparer.OrdinalIgnoreCase);
    }

    public IPricingStrategy Resolve(string strategyName)
    {
        if (string.IsNullOrWhiteSpace(strategyName)
            || !_strategies.TryGetValue(strategyName, out var strategy))
        {
            throw new PricingConfigurationException($"Unknown pricing strategy '{strategyName}'.");
        }

        return strategy;
    }
}
