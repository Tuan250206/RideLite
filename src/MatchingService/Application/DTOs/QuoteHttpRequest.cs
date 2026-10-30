namespace MatchingService.DTOs;

public sealed class QuoteHttpRequest
{
    public decimal? DistanceKm { get; set; }
    public decimal? EstimatedTimeMinutes { get; set; }
}
