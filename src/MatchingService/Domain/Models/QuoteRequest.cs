namespace MatchingService.Domain.Models;

public sealed record QuoteRequest
{
    public decimal DistanceKm { get; }
    public decimal EstimatedTimeMinutes { get; }

    public QuoteRequest(decimal distanceKm, decimal estimatedTimeMinutes)
    {
        if (distanceKm < 0m)
            throw new ArgumentOutOfRangeException(nameof(distanceKm), "Distance must be non-negative.");
        if (estimatedTimeMinutes < 0m)
            throw new ArgumentOutOfRangeException(nameof(estimatedTimeMinutes), "Estimated time must be non-negative.");

        DistanceKm = distanceKm;
        EstimatedTimeMinutes = estimatedTimeMinutes;
    }
}
