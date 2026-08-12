using System.ComponentModel.DataAnnotations;

namespace FastFoodPOS.API.Dtos;

public class CategoryCreateDto
{
    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;
    [MaxLength(500)]
    public string? Image { get; set; }
}

public class CategoryUpdateDto
{
    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;
    [MaxLength(500)]
    public string? Image { get; set; }
}

public class ProductCreateDto
{
    [Required]
    public int CategoryId { get; set; }
    [Required, MaxLength(150)]
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? LargeImage { get; set; }
    public string? SmallImage { get; set; }
    [Range(0, double.MaxValue)]
    public decimal Price { get; set; }
}

public class ProductUpdateDto
{
    public int CategoryId { get; set; }
    [Required, MaxLength(150)]
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? LargeImage { get; set; }
    public string? SmallImage { get; set; }
    [Range(0, double.MaxValue)]
    public decimal Price { get; set; }
}

public class OrderItemCreateDto
{
    public int ProductId { get; set; }
    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }
}

public class OrderCreateDto
{
    [MinLength(1)]
    public List<OrderItemCreateDto> Items { get; set; } = new();
    public string? PaymentMethod { get; set; }
    public string? OrderType { get; set; }
    public string? CustomerName { get; set; }
    public string? CustomerEmail { get; set; }
}

public class OrderStatusUpdateDto
{
    [Required]
    public string Status { get; set; } = string.Empty;
}

public class OrderEmailRequestDto
{
    /// <summary>Optional override. When omitted, the order's stored customer_email is used.</summary>
    [MaxLength(255)]
    [EmailAddress]
    public string? Email { get; set; }
}

public class AiChatRequestDto
{
    [Required, MinLength(1), MaxLength(2000)]
    public string Message { get; set; } = string.Empty;
}

public class AiChatResponseDto
{
    public string Reply { get; set; } = string.Empty;
    public List<string> ToolsUsed { get; set; } = new();
    public object? Data { get; set; }
}
