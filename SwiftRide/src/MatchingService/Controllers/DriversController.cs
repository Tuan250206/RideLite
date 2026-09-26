using MatchingService.Models;
using MatchingService.Services;
using Microsoft.AspNetCore.Mvc;

namespace MatchingService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DriversController : ControllerBase
{
    private readonly MongoDbService _mongoDbService;

    public DriversController(MongoDbService mongoDbService)
    {
        _mongoDbService = mongoDbService;
    }

    // 1. Lấy danh sách tài xế đang rảnh từ MongoDB
    [HttpGet("available")]
    public async Task<IActionResult> GetAvailableDrivers()
    {
        var drivers = await _mongoDbService.GetAvailableDriversAsync();
        return Ok(drivers);
    }

    // 2. Thêm tài xế mới vào MongoDB
    [HttpPost]
    public async Task<IActionResult> CreateDriver([FromBody] Driver driver)
    {
        await _mongoDbService.CreateDriverAsync(driver);
        return Ok(new { Message = "Thêm tài xế thành công!", Driver = driver });
    }
}