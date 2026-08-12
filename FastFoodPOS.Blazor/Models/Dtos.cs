using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FastFoodPOS.Blazor.Models;

public class CategoryDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Image { get; set; }
}

public sealed class ApiActionResult<T>
{
    public bool Ok { get; init; }
    public int StatusCode { get; init; }
    public string? Detail { get; init; }
    public T? Data { get; init; }

    public static ApiActionResult<T> Success(int statusCode, T? data = default) =>
        new() { Ok = true, StatusCode = statusCode, Data = data };

    public static ApiActionResult<T> Fail(int statusCode, string detail) =>
        new() { Ok = false, StatusCode = statusCode, Detail = detail };
}

public class ProductDto
{
    public int Id { get; set; }
    [JsonPropertyName("category_id")]
    public int CategoryId { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    [JsonPropertyName("large_image")]
    public string? LargeImage { get; set; }
    [JsonPropertyName("small_image")]
    public string? SmallImage { get; set; }
    public decimal Price { get; set; }
}

public class UploadResultDto
{
    public string? Url { get; set; }
    public string? Path { get; set; }
}

public class CartItem
{
    public int ProductId { get; set; }
    public string Name { get; set; } = "";
    public string? Image { get; set; }
    public string Size { get; set; } = "regular";
    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
}

public class OrderCreateRequest
{
    public List<OrderItemRequest> Items { get; set; } = new();
    [JsonPropertyName("payment_method")]
    public string? PaymentMethod { get; set; }
    [JsonPropertyName("order_type")]
    public string? OrderType { get; set; }
    [JsonPropertyName("customer_name")]
    public string? CustomerName { get; set; }
    [JsonPropertyName("customer_email")]
    public string? CustomerEmail { get; set; }
}

public class OrderItemRequest
{
    [JsonPropertyName("product_id")]
    public int ProductId { get; set; }
    public int Quantity { get; set; }
}

public class OrderResponse
{
    public int Id { get; set; }
    [JsonPropertyName("order_number")]
    public string OrderNumber { get; set; } = "";
    public decimal Subtotal { get; set; }
    [JsonPropertyName("gst_amount")]
    public decimal GstAmount { get; set; }
    [JsonPropertyName("total_amount")]
    public decimal TotalAmount { get; set; }
    public string Status { get; set; } = "";
    [JsonPropertyName("payment_method")]
    public string? PaymentMethod { get; set; }
    [JsonPropertyName("order_type")]
    public string? OrderType { get; set; }
    [JsonPropertyName("customer_name")]
    public string? CustomerName { get; set; }
    [JsonPropertyName("customer_email")]
    public string? CustomerEmail { get; set; }
    [JsonPropertyName("created_date")]
    public DateTime CreatedDate { get; set; }
    [JsonPropertyName("email_sent")]
    public bool EmailSent { get; set; }
    [JsonPropertyName("email_error")]
    public string? EmailError { get; set; }
    public List<OrderItemResponse>? Items { get; set; }
}

public class OrderItemResponse
{
    public int Id { get; set; }
    [JsonPropertyName("product_id")]
    public int ProductId { get; set; }
    [JsonPropertyName("product_name")]
    public string? ProductName { get; set; }
    public int Quantity { get; set; }
    public decimal Price { get; set; }
}

public class DashboardDto
{
    [JsonPropertyName("total_sales")]
    public decimal TotalSales { get; set; }
    [JsonPropertyName("net_sales")]
    public decimal NetSales { get; set; }
    [JsonPropertyName("gst_collected")]
    public decimal GstCollected { get; set; }
    [JsonPropertyName("order_count")]
    public int OrderCount { get; set; }
    [JsonPropertyName("average_order_value")]
    public decimal AverageOrderValue { get; set; }
    [JsonPropertyName("pending_orders")]
    public int PendingOrders { get; set; }
    [JsonPropertyName("confirmed_orders")]
    public int ConfirmedOrders { get; set; }
    [JsonPropertyName("preparing_orders")]
    public int PreparingOrders { get; set; }
    [JsonPropertyName("ready_orders")]
    public int ReadyOrders { get; set; }
    [JsonPropertyName("completed_orders")]
    public int CompletedOrders { get; set; }
    [JsonPropertyName("cancelled_orders")]
    public int CancelledOrders { get; set; }
    [JsonPropertyName("top_products")]
    public List<ChartPointDto>? TopProducts { get; set; }
    [JsonPropertyName("orders_by_status")]
    public List<ChartPointDto>? OrdersByStatus { get; set; }
    [JsonPropertyName("daily_sales")]
    public List<ChartPointDto>? DailySales { get; set; }
    [JsonPropertyName("monthly_sales")]
    public List<ChartPointDto>? MonthlySales { get; set; }
    [JsonPropertyName("category_sales")]
    public List<ChartPointDto>? CategorySales { get; set; }
    [JsonPropertyName("order_type_sales")]
    public List<ChartPointDto>? OrderTypeSales { get; set; }
    [JsonPropertyName("payment_sales")]
    public List<ChartPointDto>? PaymentSales { get; set; }
    [JsonPropertyName("hourly_orders")]
    public List<ChartPointDto>? HourlyOrders { get; set; }
    [JsonPropertyName("revenue_vs_gst")]
    public List<RevenueGstPointDto>? RevenueVsGst { get; set; }
    [JsonPropertyName("recent_orders")]
    public List<RecentOrderDto>? RecentOrders { get; set; }
    public string? Preset { get; set; }
}

public class ChartPointDto
{
    public string? Label { get; set; }
    public decimal Value { get; set; }
}

public class RevenueGstPointDto
{
    public string? Label { get; set; }
    public decimal Net { get; set; }
    public decimal Gst { get; set; }
}

public class RecentOrderDto
{
    public int Id { get; set; }
    [JsonPropertyName("order_number")]
    public string? OrderNumber { get; set; }
    [JsonPropertyName("total_amount")]
    public decimal TotalAmount { get; set; }
    public string? Status { get; set; }
    [JsonPropertyName("payment_method")]
    public string? PaymentMethod { get; set; }
    [JsonPropertyName("order_type")]
    public string? OrderType { get; set; }
    [JsonPropertyName("created_date")]
    public DateTime CreatedDate { get; set; }
    [JsonPropertyName("customer_name")]
    public string? CustomerName { get; set; }
}

public class SalesReportDto
{
    [JsonPropertyName("total_sales")]
    public decimal TotalSales { get; set; }
    [JsonPropertyName("net_sales")]
    public decimal NetSales { get; set; }
    [JsonPropertyName("gst_collected")]
    public decimal GstCollected { get; set; }
    [JsonPropertyName("order_count")]
    public int OrderCount { get; set; }
    [JsonPropertyName("average_order_value")]
    public decimal AverageOrderValue { get; set; }
    [JsonPropertyName("cancelled_orders")]
    public int CancelledOrders { get; set; }
}

public class TopProductDto
{
    [JsonPropertyName("product_id")]
    public int ProductId { get; set; }
    [JsonPropertyName("product_name")]
    public string? ProductName { get; set; }
    [JsonPropertyName("quantity_sold")]
    public int QuantitySold { get; set; }
    public decimal Revenue { get; set; }
}

public class AiChatResponse
{
    public string Reply { get; set; } = "";
    [JsonPropertyName("tools_used")]
    public List<string>? ToolsUsed { get; set; }
}

public static class JsonOpts
{
    public static readonly JsonSerializerOptions Default = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };
}
