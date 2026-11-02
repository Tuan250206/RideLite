using MatchingService.Application.Interfaces;
using MatchingService.Domain.Models;
using MatchingService.Domain.Services;

namespace MatchingService.Application.Services;

public sealed class QuotePricingService
{
    private readonly IPricingConfigRepository _configRepository;
    private readonly IPricingStrategyResolver _strategyResolver;
    private readonly RoundingPolicy _roundingPolicy;
    private readonly TimeProvider _timeProvider;
    private readonly string _defaultStrategy;

    public QuotePricingService(
        IPricingConfigRepository configRepository,
        IPricingStrategyResolver strategyResolver,
        RoundingPolicy roundingPolicy,
        TimeProvider timeProvider,
        string defaultStrategy)
    {
        _configRepository = configRepository ?? throw new ArgumentNullException(nameof(configRepository));
        _strategyResolver = strategyResolver ?? throw new ArgumentNullException(nameof(strategyResolver));
        _roundingPolicy = roundingPolicy ?? throw new ArgumentNullException(nameof(roundingPolicy));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _defaultStrategy = string.IsNullOrWhiteSpace(defaultStrategy)
            ? throw new ArgumentException("Default strategy is required.", nameof(defaultStrategy))
            : defaultStrategy;
    }

    public async Task<QuoteResult> QuoteAsync(QuoteRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var quoteTimeUtc = _timeProvider.GetUtcNow();
        var config = await _configRepository.GetEffectiveAsync(quoteTimeUtc, cancellationToken);
        if (config is null)
            throw new PricingConfigurationException("No active pricing configuration is available.");

        var strategy = _strategyResolver.Resolve(_defaultStrategy);
        var factors = strategy.GetFactors(config);
        var unroundedFare = PricingFormula.Calculate(config, request, factors);
        return new QuoteResult(_roundingPolicy.Round(unroundedFare));
    }
}
