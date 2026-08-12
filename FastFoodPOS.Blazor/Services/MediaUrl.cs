namespace FastFoodPOS.Blazor.Services;

/// <summary>
/// Resolves product/category image paths the same way the legacy ApiService did.
/// /uploads/* → API host; ../images/* → Blazor wwwroot/images.
/// </summary>
public class MediaUrl
{
    private readonly string _apiBase;

    public MediaUrl(IConfiguration config)
    {
        var configured = config["ApiBaseUrl"];
        _apiBase = string.IsNullOrWhiteSpace(configured)
            ? "" // same-origin relative URLs
            : configured.TrimEnd('/');
    }

    public string Resolve(string? path, string? fallback = null)
    {
        if (string.IsNullOrWhiteSpace(path))
            return fallback ?? KioskCatalog.DefaultProductImage;

        path = path.Trim();

        // Prefer curated category PNGs over broken/relative DB paths that break the card layout
        if (path.Contains("combos.png", StringComparison.OrdinalIgnoreCase) &&
            path.Contains("categories", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrEmpty(fallback))
            return fallback;

        if (path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return path;

        if (path.StartsWith("../images/", StringComparison.OrdinalIgnoreCase))
            return path["../".Length..];

        if (path.StartsWith("./images/", StringComparison.OrdinalIgnoreCase))
            return path[2..];

        if (path.StartsWith("images/", StringComparison.OrdinalIgnoreCase))
            return path;

        if (path.StartsWith("/images/", StringComparison.OrdinalIgnoreCase))
            return path.TrimStart('/');

        if (path.StartsWith("/uploads", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("uploads/", StringComparison.OrdinalIgnoreCase))
        {
            var p = path.StartsWith('/') ? path : "/" + path;
            return _apiBase + p;
        }

        if (path.StartsWith('/'))
            return _apiBase + path;

        return path;
    }

    public string CategoryImage(string? dbPath, string? categoryName) =>
        Resolve(dbPath, KioskCatalog.FallbackImageFor(categoryName));

    public string ProductImage(string? large, string? small) =>
        Resolve(large ?? small, KioskCatalog.DefaultProductImage);
}
