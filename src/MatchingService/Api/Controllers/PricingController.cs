using Microsoft.AspNetCore.Mvc;
using MatchingService.Application.Services;
using MatchingService.Domain.Models;

namespace MatchingService.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PricingController : ControllerBase
{
    private readonly QuotePricingService _quotePricingService;

    public PricingController(QuotePricingService quotePricingService)
    {
        _quotePricingService = quotePricingService;
    }

    [HttpPost("quote")]
    public async Task<IActionResult> QuotePrice([FromBody] QuoteRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _quotePricingService.QuoteAsync(request, cancellationToken);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
