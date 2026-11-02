namespace MatchingService.Domain.Services;

public sealed class RoundingPolicy
{
    public int Scale { get; }
    public MidpointRounding Mode { get; }

    public RoundingPolicy(int scale = 2, MidpointRounding mode = MidpointRounding.AwayFromZero)
    {
        if (scale is < 0 or > 28)
            throw new ArgumentOutOfRangeException(nameof(scale), "Scale must be between 0 and 28.");
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode), "Unknown midpoint rounding mode.");

        Scale = scale;
        Mode = mode;
    }

    public decimal Round(decimal amount) => decimal.Round(amount, Scale, Mode);
}
