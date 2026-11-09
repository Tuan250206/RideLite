using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using PaymentService.Application.DTOs;
using PaymentService.Application.Interfaces;

namespace PaymentService.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class PaymentAccountsController : ControllerBase
{
    private readonly IPaymentAccountService _paymentAccountService;

    public PaymentAccountsController(IPaymentAccountService paymentAccountService)
    {
        _paymentAccountService = paymentAccountService;
    }

    [HttpPost]
    public async Task<IActionResult> CreateAccount([FromBody] CreatePaymentAccountRequestDto request)
    {
        var result = await _paymentAccountService.CreatePaymentAccountAsync(request);
        return CreatedAtAction(nameof(GetById), new { id = result.AccountId }, result);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var result = await _paymentAccountService.GetPaymentAccountByIdAsync(id);
        if (result == null) return NotFound(new { message = "Không tìm thấy tài khoản ví." });
        return Ok(result);
    }

    [HttpGet("owner/{ownerId}")]
    public async Task<IActionResult> GetByOwner(string ownerId)
    {
        var result = await _paymentAccountService.GetPaymentAccountByOwnerIdAsync(ownerId);
        if (result == null) return NotFound(new { message = "Người dùng chưa có tài khoản ví." });
        return Ok(result);
    }
    [HttpPost("{id:guid}/topup")]
    public async Task<IActionResult> TopUp(Guid id, [FromBody] TopUpBalanceRequestDto request)
    {
        var result = await _paymentAccountService.TopUpBalanceAsync(id, request.Amount);
        if (result == null) return BadRequest(new { message = "Nạp tiền thất bại (số tiền phải > 0 hoặc tài khoản không tồn tại)." });
        return Ok(result);
    }
}