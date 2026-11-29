using MatchingService.Api.Controllers;
using MatchingService.Application.Interfaces;
using MatchingService.Application.Services;
using MatchingService.Domain.Models;
using MatchingService.Domain.Services;
using MatchingService.Domain.Strategies;
using MatchingService.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

namespace PricingService.Tests.Api;

public sealed class PricingFailureRegressionTests
{
    [Fact]
    public async Task Dependency_timeout_returns_safe_503()
    {
        var controller = Controller(new Repository((_, _) =>
            Task.FromException<PricingConfig>(new TimeoutException("private-host:27017 internal topology"))));
        var result = Assert.IsType<ObjectResult>(await controller.QuotePrice(Valid(), CancellationToken.None));
        Assert.Equal(503, result.StatusCode);
        var problem = Assert.IsType<ProblemDetails>(result.Value);
        Assert.DoesNotContain("private-host", problem.Detail!);
    }

    [Fact]
    public async Task Unexpected_exception_returns_safe_500()
    {
        var controller = Controller(new Repository((_, _) =>
            Task.FromException<PricingConfig>(new InvalidOperationException("private implementation detail"))));
        var result = Assert.IsType<ObjectResult>(await controller.QuotePrice(Valid(), CancellationToken.None));
        Assert.Equal(500, result.StatusCode);
        Assert.DoesNotContain("private implementation", Assert.IsType<ProblemDetails>(result.Value).Detail!);
    }

    [Fact]
    public async Task In_flight_client_cancellation_is_forwarded_and_not_converted_to_bad_request()
    {
        using var cts = new CancellationTokenSource();
        var entered = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var controller = Controller(new Repository(async (_, token) =>
        {
            entered.TrySetResult(token);
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            throw new InvalidOperationException("Unreachable");
        }));
        var task = controller.QuotePrice(Valid(), cts.Token);
        Assert.Equal(cts.Token, await entered.Task.WaitAsync(TimeSpan.FromSeconds(2)));
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
    }

    [Fact]
    public void Exact_effective_timestamp_is_inclusive_in_matching_selection()
    {
        var now = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
        var selected = MatchingService.Infrastructure.Mapping.PricingConfigSelection.SelectEffective(
            new MatchingService.Infrastructure.Models.PricingConfigDocument[]
            {
                new() { Id = "old", EffectiveFrom = now.AddSeconds(-1).UtcDateTime },
                new() { Id = "exact", EffectiveFrom = now.UtcDateTime },
                new() { Id = "future", EffectiveFrom = now.AddSeconds(1).UtcDateTime }
            }, now);
        Assert.Equal("exact", selected!.Id);
    }

    private static QuoteHttpRequest Valid() => new() { DistanceKm = 2, EstimatedTimeMinutes = 3 };

    private static PricingController Controller(IPricingConfigRepository repo)
    {
        var service = new QuotePricingService(repo,
            new PricingStrategyResolver(new IPricingStrategy[] { new StandardPricingStrategy() }),
            new RoundingPolicy(), TimeProvider.System, "Standard");
        return new PricingController(service, NullLogger<PricingController>.Instance);
    }

    private sealed class Repository(Func<DateTimeOffset, CancellationToken, Task<PricingConfig>> action) : IPricingConfigRepository
    {
        public Task<PricingConfig> GetEffectiveAsync(DateTimeOffset time, CancellationToken token) => action(time, token);
    }
}
