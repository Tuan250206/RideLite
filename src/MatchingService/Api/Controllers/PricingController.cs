using Microsoft.AspNetCore.Mvc;
using MatchingService.Application.Services;
using MatchingService.Domain.Models;
using MatchingService.DTOs;
using MongoDB.Driver;
using MongoDB.Bson;

namespace MatchingService.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PricingController(
    QuotePricingService quotePricingService,
    ILogger<PricingController> logger) : ControllerBase
{
    [HttpPost("quote")]
    public async Task<IActionResult> QuotePrice([FromBody] QuoteHttpRequest request, CancellationToken cancellationToken)
    {
        if (request.DistanceKm is null or < 0)
            ModelState.AddModelError(nameof(request.DistanceKm), "Distance must be provided and non-negative.");
        if (request.EstimatedTimeMinutes is null or < 0)
            ModelState.AddModelError(nameof(request.EstimatedTimeMinutes), "Estimated time must be provided and non-negative.");
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = await quotePricingService.QuoteAsync(
                new QuoteRequest(request.DistanceKm!.Value, request.EstimatedTimeMinutes!.Value), cancellationToken);
            return Ok(result);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("Pricing request cancelled by client");
            throw;
        }
        catch (Exception ex) when (ex is MongoConnectionException or MongoNodeIsRecoveringException or MongoNotPrimaryException or TimeoutException)
        {
            logger.LogWarning(ex, "Pricing dependency unavailable");
            return Problem(statusCode: 503, title: "Service Unavailable",
                detail: "Pricing service is temporarily unavailable.");
        }
        catch (Exception ex) when (ex is PricingConfigurationException or BsonSerializationException or FormatException or OverflowException)
        {
            logger.LogWarning(ex, "Pricing configuration or calculation rejected");
            return Problem(statusCode: 400, title: "Pricing request cannot be processed",
                detail: "The pricing configuration or requested calculation is invalid.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected pricing error");
            return Problem(statusCode: 500, title: "Internal Server Error",
                detail: "An unexpected pricing error occurred.");
        }
    }
}
