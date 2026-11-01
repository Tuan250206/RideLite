using Microsoft.AspNetCore.Mvc;
using MatchingService.DTOs;
using Pricing.Application.Services;
using Pricing.Domain.Models;

namespace MatchingService.Controllers;

[ApiController]
[Route("")]
public sealed class PricingController : ControllerBase
{
    private readonly QuotePricingService _quotePricingService;

    public PricingController(QuotePricingService quotePricingService)
    {
        _quotePricingService = quotePricingService ?? throw new ArgumentNullException(nameof(quotePricingService));
    }

    [HttpPost("quote")]
    [ProducesResponseType(typeof(QuoteHttpResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<QuoteHttpResponse>> Quote(
        [FromBody] QuoteHttpRequest request,
        CancellationToken cancellationToken)
    {
        if (request.DistanceKm is null || request.EstimatedTimeMinutes is null)
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Invalid quote request",
                Detail = "distanceKm and estimatedTimeMinutes are required."
            });

        if (request.DistanceKm < 0m || request.EstimatedTimeMinutes < 0m)
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Invalid quote request",
                Detail = "distanceKm and estimatedTimeMinutes must be non-negative."
            });

        try
        {
            var quoteRequest = new QuoteRequest(request.DistanceKm.Value, request.EstimatedTimeMinutes.Value);
            var result = await _quotePricingService.QuoteAsync(quoteRequest, cancellationToken);
            return Ok(new QuoteHttpResponse(result.QuotedFare));
        }
        catch (PricingConfigurationException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "Pricing configuration unavailable",
                Detail = "A valid active pricing configuration is not available."
            });
        }
    }
}
