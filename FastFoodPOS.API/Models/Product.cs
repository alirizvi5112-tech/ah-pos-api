namespace FastFoodPOS.API.Models;

public class Product
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? LargeImage { get; set; }
    public string? SmallImage { get; set; }
    public decimal Price { get; set; }
}
