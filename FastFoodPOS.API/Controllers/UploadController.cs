using Microsoft.AspNetCore.Mvc;

namespace FastFoodPOS.API.Controllers;

[ApiController]
[Route("api/v1/upload")]
public class UploadController : ControllerBase
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    private const long MaxBytes = 5 * 1024 * 1024;

    private readonly IWebHostEnvironment _env;
    public UploadController(IWebHostEnvironment env) => _env = env;

    [HttpPost("image")]
    [RequestSizeLimit(MaxBytes + 1024)]
    public async Task<IActionResult> UploadImage(IFormFile file, [FromQuery] string folder = "products")
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { detail = "No file uploaded." });

        if (file.Length > MaxBytes)
            return BadRequest(new { detail = "Image must be 5 MB or smaller." });

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
            return BadRequest(new { detail = "Only JPG, JPEG, PNG, and WEBP images are allowed." });

        folder = string.Concat(folder.Where(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_'));
        if (string.IsNullOrEmpty(folder)) folder = "products";

        var uploadRoot = Path.Combine(_env.ContentRootPath, "Uploads", folder);
        Directory.CreateDirectory(uploadRoot);
        var name = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var path = Path.Combine(uploadRoot, name);
        await using (var stream = System.IO.File.Create(path))
            await file.CopyToAsync(stream);

        var url = $"/uploads/{folder}/{name}";
        return Ok(new { url, path = url });
    }
}
