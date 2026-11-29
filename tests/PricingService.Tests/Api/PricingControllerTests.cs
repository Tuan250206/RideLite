using MatchingService.Api.Controllers;
using MatchingService.Application.Interfaces;
using MatchingService.Application.Services;
using MatchingService.Domain.Models;
using MatchingService.Domain.Services;
using MatchingService.Domain.Strategies;
using Microsoft.AspNetCore.Mvc;
using MatchingService.DTOs;
using Microsoft.Extensions.Logging.Abstractions;

namespace PricingService.Tests.Api;

public sealed class PricingControllerTests
{
    [Fact]
    public async Task Valid_request_returns_quoted_fare()
    {
        var controller = CreateController(PricingConfig.Create(
            "cfg", 100m, 20m, 1m, 10m, 0m, 0.1m, DateTimeOffset.UtcNow));

        var action = await controller.QuotePrice(new QuoteHttpRequest { DistanceKm = 2m, EstimatedTimeMinutes = 3m }, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(action);
        var response = Assert.IsType<QuoteResult>(ok.Value);
        Assert.Equal(297m, response.QuotedFare);
    }

    [Fact]
    public async Task Missing_configuration_returns_bad_request()
    {
        var controller = CreateController(null);

        var action = await controller.QuotePrice(new QuoteHttpRequest { DistanceKm = 0m, EstimatedTimeMinutes = 0m }, CancellationToken.None);

        Assert.Equal(400, Assert.IsType<ObjectResult>(action).StatusCode);
    }

    private static PricingController CreateController(PricingConfig? config)
    {
        var repository = new FakeRepository(config);
        var resolver = new PricingStrategyResolver(new IPricingStrategy[] { new StandardPricingStrategy() });
        var service = new QuotePricingService(repository, resolver, new RoundingPolicy(),
            TimeProvider.System, "Standard");
        return new PricingController(service, NullLogger<PricingController>.Instance);
    }

    private sealed class FakeRepository(PricingConfig? config) : IPricingConfigRepository
    {
        public Task<PricingConfig> GetEffectiveAsync(DateTimeOffset quoteTimeUtc, CancellationToken cancellationToken) =>
            config is null
                ? Task.FromException<PricingConfig>(new PricingConfigurationException("No active pricing configuration."))
                : Task.FromResult(config);
    }
}
