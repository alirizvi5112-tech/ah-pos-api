using FastFoodPOS.API.Dtos;
using FastFoodPOS.API.Services;
using Microsoft.AspNetCore.Mvc;

namespace FastFoodPOS.API.Controllers;

[ApiController]
[Route("api/v1/admin")]
public class AdminController : ControllerBase
{
    private readonly AdminService _admin;
    public AdminController(AdminService admin) => _admin = admin;

    [HttpGet("stats")]
    public async Task<IActionResult> Stats() => Ok(await _admin.GetStatsAsync());
}

[ApiController]
[Route("api/v1/admin/reports")]
public class ReportsController : ControllerBase
{
    private readonly ReportService _reports;
    public ReportsController(ReportService reports) => _reports = reports;

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard([FromQuery] string? preset = "last_30_days") =>
        Ok(await _reports.GetDashboardAsync(preset));

    [HttpGet("sales")]
    public async Task<IActionResult> Sales([FromQuery] string? preset = "today") =>
        Ok(await _reports.GetSalesAsync(preset));

    [HttpGet("top-products")]
    public async Task<IActionResult> TopProducts([FromQuery] string? preset = "last_30_days", [FromQuery] int limit = 10) =>
        Ok(await _reports.GetTopProductsAsync(preset, limit));
}

[ApiController]
[Route("api/v1/admin/ai")]
public class AIController : ControllerBase
{
    private readonly AIService _ai;
    public AIController(AIService ai) => _ai = ai;

    [HttpPost("chat")]
    public async Task<IActionResult> Chat([FromBody] AiChatRequestDto dto)
    {
        var result = await _ai.ChatAsync(dto.Message);
        return Ok(new
        {
            reply = result.Reply,
            tools_used = result.ToolsUsed,
            data = result.Data
        });
    }
}
