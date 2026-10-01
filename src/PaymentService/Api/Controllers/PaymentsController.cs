using Microsoft.AspNetCore.Mvc;
using PaymentService.Application.DTOs;
using PaymentService.Application.Interfaces;

namespace PaymentService.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PaymentsController : ControllerBase
{
    private readonly IPaymentService _paymentService;

    public PaymentsController(IPaymentService paymentService)
    {
        _paymentService = paymentService;
    }

    [HttpPost]
    public async Task<IActionResult> ProcessPayment([FromForm] PaymentRequestDto request)
    {
        var result = await _paymentService.ProcessTripPaymentAsync(request);

        if (result.Status == "FAILED")
        {
            return BadRequest(result);
        }

        return Ok(result);
    }
}