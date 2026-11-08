using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace PaymentService.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IConfiguration _configuration;

    public AuthController(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    [HttpPost("login")]
    public IActionResult Login([FromBody] LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(new { Message = "Email và mật khẩu không được để trống." });
        }

        // Phân quyền giả lập: nếu email chứa chữ "driver" thì gán quyền Driver, ngược lại là Rider
        var role = request.Email.Contains("driver", StringComparison.OrdinalIgnoreCase) ? "Driver" : "Rider";
        var token = GenerateJwtToken(request.Email, role);

        return Ok(new
        {
            Message = "Đăng nhập thành công!",
            AccessToken = token,
            TokenType = "Bearer",
            Role = role
        });
    }

    private string GenerateJwtToken(string email, string role)
    {
        var jwtSettings = _configuration.GetSection("JwtSettings");
        var secretKey = jwtSettings["Secret"] ?? "SwiftRideSuperSecretKeyJwtAuth2026SecureVaultKey123!";
        var key = Encoding.UTF8.GetBytes(secretKey);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Email, email),
            new Claim(ClaimTypes.Role, role)
        };

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddHours(3),
            Issuer = jwtSettings["Issuer"] ?? "SwiftRide.AuthService",
            Audience = jwtSettings["Audience"] ?? "SwiftRide.Client",
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
        };

        var handler = new JwtSecurityTokenHandler();
        var token = handler.CreateToken(tokenDescriptor);
        return handler.WriteToken(token);
    }
}

public record LoginRequest(string Email, string Password);