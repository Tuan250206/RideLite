using Pricing.Domain.Services;
using Xunit;

namespace PricingService.Tests.Domain;

public sealed class RoundingPolicyTests
{
    [Theory]
    [InlineData(1.225, 1.23)]
    [InlineData(-1.225, -1.23)]
    [InlineData(1.224, 1.22)]
    public void Rounds_final_amount_using_away_from_zero(decimal amount, decimal expected)
    {
        Assert.Equal(expected, new RoundingPolicy(2, MidpointRounding.AwayFromZero).Round(amount));
    }

    [Fact]
    public void Rejects_scale_outside_decimal_rounding_range()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RoundingPolicy(29, MidpointRounding.AwayFromZero));
    }

    [Fact]
    public void Rejects_unknown_rounding_mode()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RoundingPolicy(2, (MidpointRounding)99));
    }
}
