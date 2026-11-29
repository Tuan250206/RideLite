using System.ComponentModel.DataAnnotations;

namespace MatchingService.DTOs;

public sealed class QuoteHttpRequest
{
    [Required]
    public decimal? DistanceKm { get; set; }

    [Required]
    public decimal? EstimatedTimeMinutes { get; set; }
}
