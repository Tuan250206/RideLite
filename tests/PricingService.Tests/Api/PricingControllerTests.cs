using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Pricing.Application.Interfaces;
using Pricing.Application.Services;
using Pricing.Domain.Models;
using Pricing.Domain.Services;
using Pricing.Domain.Strategies;
using MatchingService.Controllers;
using MatchingService.DTOs;
using Xunit;

namespace PricingService.Tests.Api;

public sealed class PricingControllerTests
{
    [Fact]
    public async Task Valid_request_returns_only_quoted_fare()
    {
        var controller = CreateController(PricingConfig.Create(
            "cfg", 100m, 20m, 1m, 10m, 0m, 0.1m, DateTimeOffset.UtcNow));

        var action = await controller.Quote(new QuoteHttpRequest
        {
            DistanceKm = 2m,
            EstimatedTimeMinutes = 3m
        }, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(action.Result);
        var response = Assert.IsType<QuoteHttpResponse>(ok.Value);
        Assert.Equal(297m, response.QuotedFare);
    }

    public static IEnumerable<object?[]> InvalidInputs => new object?[][]
    {
        new object?[] { null, 5m },
        new object?[] { 2m, null },
        new object?[] { -1m, 5m },
        new object?[] { 2m, -1m }
    };

    [Theory]
    [MemberData(nameof(InvalidInputs))]
    public async Task Invalid_or_missing_input_returns_bad_request(decimal? distanceKm, decimal? minutes)
    {
        var controller = CreateController(PricingConfig.Create(
            "cfg", 100m, 20m, 1m, 0m, 0m, 0m, DateTimeOffset.UtcNow));

        var action = await controller.Quote(new QuoteHttpRequest
        {
            DistanceKm = distanceKm,
            EstimatedTimeMinutes = minutes
        }, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(action.Result);
    }

    [Fact]
    public async Task Missing_configuration_returns_service_unavailable_not_zero_quote()
    {
        var controller = CreateController(null);
        var action = await controller.Quote(new QuoteHttpRequest
        {
            DistanceKm = 0m,
            EstimatedTimeMinutes = 0m
        }, CancellationToken.None);

        var error = Assert.IsType<ObjectResult>(action.Result);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, error.StatusCode);
        Assert.IsNotType<QuoteHttpResponse>(error.Value);
    }

    private static PricingController CreateController(PricingConfig? config)
    {
        var repository = new FakeRepository(config);
        var resolver = new PricingStrategyResolver(new IPricingStrategy[] { new StandardPricingStrategy() });
        var service = new QuotePricingService(repository, resolver, new RoundingPolicy(),
            TimeProvider.System, "Standard");
        return new PricingController(service);
    }

    private sealed class FakeRepository(PricingConfig? config) : IPricingConfigRepository
    {
        public Task<PricingConfig> GetEffectiveAsync(DateTimeOffset quoteTimeUtc, CancellationToken cancellationToken) =>
            config is null
                ? Task.FromException<PricingConfig>(new PricingConfigurationException("No active pricing configuration."))
                : Task.FromResult(config);
    }
}
