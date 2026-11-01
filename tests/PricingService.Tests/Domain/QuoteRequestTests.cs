using Pricing.Domain.Models;
using Xunit;

namespace PricingService.Tests.Domain;

public sealed class QuoteRequestTests
{
    [Fact]
    public void Rejects_negative_distance()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new QuoteRequest(-0.1m, 5m));
    }

    [Fact]
    public void Rejects_negative_estimated_time()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new QuoteRequest(1m, -0.1m));
    }

    [Fact]
    public void Allows_zero_distance_and_time_for_validation_cases()
    {
        var request = new QuoteRequest(0m, 0m);
        Assert.Equal(0m, request.DistanceKm);
        Assert.Equal(0m, request.EstimatedTimeMinutes);
    }
}
