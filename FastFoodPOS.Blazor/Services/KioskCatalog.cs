namespace FastFoodPOS.Blazor.Services;

/// <summary>Category icons / fallback images from the legacy categories.html script.</summary>
public static class KioskCatalog
{
    public static readonly IReadOnlyDictionary<string, (string Icon, string Image)> CategoryMeta =
        new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
        {
            ["Burgers"] = ("bi-bag", "images/categories/burgers.png"),
            ["Beverages"] = ("bi-cup-straw", "images/categories/beverages.png"),
            ["Fries"] = ("bi-basket", "images/categories/fries.png"),
            ["Fries & Sides"] = ("bi-basket", "images/categories/fries.png"),
            ["Desserts"] = ("bi-cake2", "images/categories/desserts.png"),
            ["Sweets"] = ("bi-candy", "images/categories/sweets.png"),
            ["Combos"] = ("bi-box-seam", "images/categories/combos.png"),
            ["Breakfast"] = ("bi-sunrise", "images/categories/breakfast.png"),
            ["McCafe Treats"] = ("bi-cup-hot", "images/categories/mccafe-treats.png"),
            ["Chicken & Fish"] = ("bi-egg-fried", "images/categories/chicken-fish.png"),
            ["Happy Meal"] = ("bi-emoji-smile", "images/categories/happy-meal.png"),
            ["Extra Value Meal"] = ("bi-basket2", "images/categories/extra-value-meal.png"),
            ["Wraps"] = ("bi-journal", "images/categories/wraps.png"),
            ["Offers"] = ("bi-tag", "images/categories/offers.png")
        };

    public const string DefaultProductImage =
        "https://images.unsplash.com/photo-1568901346375-23c9450c58cd?w=400&q=80";

    public static string IconFor(string? name) =>
        CategoryMeta.TryGetValue(name ?? "", out var m) ? m.Icon : "bi-grid";

    public static string FallbackImageFor(string? name) =>
        CategoryMeta.TryGetValue(name ?? "", out var m) ? m.Image : "images/categories/burgers.png";
}
