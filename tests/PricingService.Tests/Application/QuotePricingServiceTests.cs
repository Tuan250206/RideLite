using Pricing.Domain.Models;
using Pricing.Domain.Services;
using Pricing.Domain.Strategies;
using Pricing.Application.Interfaces;
using Pricing.Application.Services;
using Xunit;

namespace PricingService.Tests.Application;

public sealed class QuotePricingServiceTests
{
    [Fact]
    public async Task Quotes_using_active_config_and_configured_strategy()
    {
        var now = DateTimeOffset.Parse("2026-10-12T00:00:00Z");
        var config = PricingConfig.Create("cfg", 100m, 20m, 1m, 10m, 0m, 0.1m, now.AddDays(-1));
        var repository = new FakeRepository(config);
        var resolver = new PricingStrategyResolver(new IPricingStrategy[] { new StandardPricingStrategy() });
        var service = new QuotePricingService(repository, resolver,
            new RoundingPolicy(2, MidpointRounding.AwayFromZero), new FixedTimeProvider(now), "Standard");

        var result = await service.QuoteAsync(new QuoteRequest(2m, 3m), CancellationToken.None);

        Assert.Equal(297m, result.QuotedFare);
        Assert.Equal(now, repository.LastQuoteTime);
    }

    [Fact]
    public async Task Missing_active_config_fails_instead_of_returning_zero_fare()
    {
        var service = new QuotePricingService(new FakeRepository(null),
            new PricingStrategyResolver(new IPricingStrategy[] { new StandardPricingStrategy() }),
            new RoundingPolicy(), new FixedTimeProvider(DateTimeOffset.UtcNow), "Standard");

        await Assert.ThrowsAsync<PricingConfigurationException>(() =>
            service.QuoteAsync(new QuoteRequest(0m, 0m), CancellationToken.None));
    }

    [Fact]
    public async Task Passes_cancellation_token_to_config_repository()
    {
        using var cancellation = new CancellationTokenSource();
        var repository = new FakeRepository(null);
        var service = new QuotePricingService(repository,
            new PricingStrategyResolver(new IPricingStrategy[] { new StandardPricingStrategy() }),
            new RoundingPolicy(), TimeProvider.System, "Standard");

        await Assert.ThrowsAsync<PricingConfigurationException>(() =>
            service.QuoteAsync(new QuoteRequest(0m, 0m), cancellation.Token));
        Assert.Equal(cancellation.Token, repository.LastCancellationToken);
    }

    private sealed class FakeRepository(PricingConfig? config) : IPricingConfigRepository
    {
        public DateTimeOffset? LastQuoteTime { get; private set; }
        public CancellationToken LastCancellationToken { get; private set; }

        public Task<PricingConfig> GetEffectiveAsync(DateTimeOffset quoteTimeUtc, CancellationToken cancellationToken)
        {
            LastQuoteTime = quoteTimeUtc;
            LastCancellationToken = cancellationToken;
            return config is null
                ? Task.FromException<PricingConfig>(new PricingConfigurationException("No active pricing configuration."))
                : Task.FromResult(config);
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
