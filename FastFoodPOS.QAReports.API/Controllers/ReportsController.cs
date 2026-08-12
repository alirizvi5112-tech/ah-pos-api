using FastFoodPOS.QAReports.API.Services;
using Microsoft.AspNetCore.Mvc;

namespace FastFoodPOS.QAReports.API.Controllers;

[ApiController]
[Route("api/v1/reports")]
public class ReportsController : ControllerBase
{
    private readonly IReportCatalogService _catalog;

    public ReportsController(IReportCatalogService catalog) => _catalog = catalog;

    [HttpGet("dashboard")]
    public IActionResult Dashboard() => Ok(_catalog.GetDashboard());

    [HttpGet]
    public IActionResult List(
        [FromQuery] string? module,
        [FromQuery] string? overall,
        [FromQuery] string? severity,
        [FromQuery] string? q) =>
        Ok(_catalog.ListReports(module, overall, severity, q));

    [HttpGet("search")]
    public IActionResult Search([FromQuery] string q)
    {
        if (string.IsNullOrWhiteSpace(q)) return BadRequest(new { detail = "Query is required." });
        return Ok(_catalog.Search(q));
    }

    [HttpGet("compare")]
    public IActionResult Compare([FromQuery] string left, [FromQuery] string right)
    {
        var result = _catalog.Compare(left, right);
        return result == null ? NotFound(new { detail = "One or both reports were not found." }) : Ok(result);
    }

    [HttpGet("{id}")]
    public IActionResult Get(string id)
    {
        var detail = _catalog.GetDetail(id);
        return detail == null ? NotFound(new { detail = "Report not found." }) : Ok(detail);
    }

    [HttpGet("{id}/download")]
    public IActionResult Download(string id)
    {
        var detail = _catalog.GetDetail(id);
        var jsonId = detail?.Summary.CompanionJsonId ?? Path.GetFileNameWithoutExtension(id);
        var path = Path.Combine(_catalog.ReportsRoot, jsonId + ".json");
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, "application/json", Path.GetFileName(path));
    }
}
