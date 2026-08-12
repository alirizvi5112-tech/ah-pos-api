using FastFoodPOS.QAReports.API.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;

namespace FastFoodPOS.QAReports.API.Controllers;

[ApiController]
[Route("api/v1/artifacts")]
public class ArtifactsController : ControllerBase
{
    private readonly IReportCatalogService _catalog;
    private readonly FileExtensionContentTypeProvider _types = new();

    public ArtifactsController(IReportCatalogService catalog) => _catalog = catalog;

    [HttpGet("file")]
    public IActionResult FileByPath([FromQuery] string path)
    {
        var full = _catalog.ResolveArtifactPath(path);
        if (full == null) return NotFound(new { detail = "Artifact not found." });
        if (!_types.TryGetContentType(full, out var contentType))
            contentType = "application/octet-stream";
        return PhysicalFile(full, contentType);
    }

    [HttpGet("trace")]
    public IActionResult Trace([FromQuery] string reportId)
    {
        var detail = _catalog.GetDetail(reportId);
        if (detail?.Summary.TracePath == null) return NotFound(new { detail = "Trace not found for report." });
        var full = _catalog.ResolveArtifactPath(detail.Summary.TracePath);
        if (full == null && System.IO.File.Exists(detail.Summary.TracePath))
            full = detail.Summary.TracePath;
        // Markdown aliases keep companion JSON id for filesystem traces
        if (full == null && !string.IsNullOrWhiteSpace(detail.Summary.CompanionJsonId))
        {
            var alt = _catalog.GetDetail(detail.Summary.CompanionJsonId);
            if (alt?.Summary.TracePath != null)
            {
                full = _catalog.ResolveArtifactPath(alt.Summary.TracePath)
                    ?? (System.IO.File.Exists(alt.Summary.TracePath) ? alt.Summary.TracePath : null);
            }
        }
        if (full == null) return NotFound(new { detail = "Trace file missing on disk." });
        return PhysicalFile(full, "application/zip", Path.GetFileName(full));
    }
}
