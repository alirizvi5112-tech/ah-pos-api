using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FastFoodPOS.Blazor.Models;

namespace FastFoodPOS.Blazor.Services;

public class ApiClient
{
    private readonly HttpClient _http;
    public ApiClient(HttpClient http) => _http = http;

    public Task<List<CategoryDto>?> GetCategoriesAsync() =>
        _http.GetFromJsonAsync<List<CategoryDto>>("api/v1/categories", JsonOpts.Default);

    public async Task<ApiActionResult<CategoryDto>> CreateCategoryAsync(CategoryDto dto)
    {
        var res = await _http.PostAsJsonAsync("api/v1/categories", new { name = dto.Name, image = dto.Image }, JsonOpts.Default);
        if (res.IsSuccessStatusCode)
        {
            var cat = await res.Content.ReadFromJsonAsync<CategoryDto>(JsonOpts.Default);
            return ApiActionResult<CategoryDto>.Success((int)res.StatusCode, cat);
        }
        return ApiActionResult<CategoryDto>.Fail((int)res.StatusCode, await ReadDetailAsync(res));
    }

    public async Task<ApiActionResult<CategoryDto>> UpdateCategoryAsync(int id, CategoryDto dto)
    {
        var res = await _http.PutAsJsonAsync($"api/v1/categories/{id}", new { name = dto.Name, image = dto.Image }, JsonOpts.Default);
        if (res.IsSuccessStatusCode)
        {
            var cat = await res.Content.ReadFromJsonAsync<CategoryDto>(JsonOpts.Default);
            return ApiActionResult<CategoryDto>.Success((int)res.StatusCode, cat);
        }
        return ApiActionResult<CategoryDto>.Fail((int)res.StatusCode, await ReadDetailAsync(res));
    }

    public async Task<ApiActionResult<object>> DeleteCategoryAsync(int id)
    {
        var res = await _http.DeleteAsync($"api/v1/categories/{id}");
        if (res.IsSuccessStatusCode)
            return ApiActionResult<object>.Success((int)res.StatusCode);
        return ApiActionResult<object>.Fail((int)res.StatusCode, await ReadDetailAsync(res));
    }

    private static async Task<string> ReadDetailAsync(HttpResponseMessage res)
    {
        try
        {
            var el = await res.Content.ReadFromJsonAsync<JsonElement>(JsonOpts.Default);
            if (el.ValueKind == JsonValueKind.Object)
            {
                if (el.TryGetProperty("detail", out var detail) && detail.ValueKind == JsonValueKind.String)
                    return detail.GetString() ?? "Request failed.";

                if (el.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in errors.EnumerateObject())
                    {
                        if (prop.Value.ValueKind == JsonValueKind.Array && prop.Value.GetArrayLength() > 0)
                        {
                            var msg = prop.Value[0].GetString();
                            if (!string.IsNullOrWhiteSpace(msg)) return msg!;
                        }
                    }
                }

                if (el.TryGetProperty("title", out var title) && title.ValueKind == JsonValueKind.String)
                    return title.GetString() ?? "Request failed.";
            }
        }
        catch { /* fall through */ }

        return res.StatusCode switch
        {
            System.Net.HttpStatusCode.Conflict =>
                "This category cannot be deleted because products are assigned to it.",
            System.Net.HttpStatusCode.BadRequest => "Please check the form and try again.",
            System.Net.HttpStatusCode.NotFound => "Category not found.",
            _ => "Request failed. Please try again."
        };
    }

    public Task<List<ProductDto>?> GetProductsAsync() =>
        _http.GetFromJsonAsync<List<ProductDto>>("api/v1/products", JsonOpts.Default);

    public Task<List<ProductDto>?> GetProductsByCategoryAsync(int categoryId) =>
        _http.GetFromJsonAsync<List<ProductDto>>($"api/v1/products/category/{categoryId}", JsonOpts.Default);

    public Task<ProductDto?> GetProductAsync(int id) =>
        _http.GetFromJsonAsync<ProductDto>($"api/v1/products/{id}", JsonOpts.Default);

    public async Task<ProductDto?> CreateProductAsync(ProductDto dto)
    {
        var res = await _http.PostAsJsonAsync("api/v1/products", new
        {
            category_id = dto.CategoryId,
            name = dto.Name,
            description = dto.Description,
            large_image = dto.LargeImage,
            small_image = dto.SmallImage,
            price = dto.Price
        }, JsonOpts.Default);
        return res.IsSuccessStatusCode ? await res.Content.ReadFromJsonAsync<ProductDto>(JsonOpts.Default) : null;
    }

    public async Task<ProductDto?> UpdateProductAsync(int id, ProductDto dto)
    {
        var res = await _http.PutAsJsonAsync($"api/v1/products/{id}", new
        {
            category_id = dto.CategoryId,
            name = dto.Name,
            description = dto.Description,
            large_image = dto.LargeImage,
            small_image = dto.SmallImage,
            price = dto.Price
        }, JsonOpts.Default);
        return res.IsSuccessStatusCode ? await res.Content.ReadFromJsonAsync<ProductDto>(JsonOpts.Default) : null;
    }

    public async Task<bool> DeleteProductAsync(int id)
    {
        var res = await _http.DeleteAsync($"api/v1/products/{id}");
        return res.IsSuccessStatusCode;
    }

    public async Task<ApiActionResult<UploadResultDto>> UploadImageAsync(
        Stream content,
        string fileName,
        string? contentType,
        string folder = "products",
        CancellationToken cancellationToken = default)
    {
        using var form = new MultipartFormDataContent();
        var streamContent = new StreamContent(content);
        streamContent.Headers.ContentType = new MediaTypeHeaderValue(
            string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType);
        form.Add(streamContent, "file", fileName);

        var res = await _http.PostAsync(
            $"api/v1/upload/image?folder={Uri.EscapeDataString(folder)}",
            form,
            cancellationToken);

        if (res.IsSuccessStatusCode)
        {
            var data = await res.Content.ReadFromJsonAsync<UploadResultDto>(JsonOpts.Default, cancellationToken);
            return ApiActionResult<UploadResultDto>.Success((int)res.StatusCode, data);
        }

        return ApiActionResult<UploadResultDto>.Fail(
            (int)res.StatusCode,
            await ReadDetailAsync(res));
    }

    public async Task<OrderResponse?> SubmitOrderAsync(OrderCreateRequest request)
    {
        var res = await _http.PostAsJsonAsync("api/v1/orders", request, JsonOpts.Default);
        if (!res.IsSuccessStatusCode)
        {
            var detail = await TryReadDetailAsync(res);
            throw new HttpRequestException(detail ?? "Order failed. Please try again.");
        }
        return await res.Content.ReadFromJsonAsync<OrderResponse>(JsonOpts.Default);
    }

    public async Task<ApiActionResult<OrderResponse>> SendOrderEmailAsync(int orderId, string? email = null)
    {
        var res = await _http.PostAsJsonAsync(
            $"api/v1/orders/{orderId}/email",
            new { email },
            JsonOpts.Default);

        if (res.IsSuccessStatusCode)
        {
            var order = await res.Content.ReadFromJsonAsync<OrderResponse>(JsonOpts.Default);
            return ApiActionResult<OrderResponse>.Success((int)res.StatusCode, order);
        }

        return ApiActionResult<OrderResponse>.Fail((int)res.StatusCode, await TryReadDetailAsync(res) ?? "Unable to send email.");
    }

    private static async Task<string?> TryReadDetailAsync(HttpResponseMessage res)
    {
        try
        {
            var el = await res.Content.ReadFromJsonAsync<JsonElement>(JsonOpts.Default);
            if (el.ValueKind == JsonValueKind.Object && el.TryGetProperty("detail", out var detail))
                return detail.GetString();
        }
        catch { /* ignore */ }
        return null;
    }

    public Task<List<OrderResponse>?> GetOrdersAsync() =>
        _http.GetFromJsonAsync<List<OrderResponse>>("api/v1/orders", JsonOpts.Default);

    public Task<List<OrderResponse>?> GetKitchenOrdersAsync() =>
        _http.GetFromJsonAsync<List<OrderResponse>>("api/v1/orders/kitchen/active", JsonOpts.Default);

    public async Task<OrderResponse?> UpdateOrderStatusAsync(int orderId, string status)
    {
        var res = await _http.PutAsJsonAsync(
            $"api/v1/orders/{orderId}/status",
            new Dictionary<string, string> { ["status"] = status },
            JsonOpts.Default);

        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync();
            throw new HttpRequestException(
                $"Status update failed ({(int)res.StatusCode}): {(string.IsNullOrWhiteSpace(body) ? res.ReasonPhrase : body)}");
        }

        return await res.Content.ReadFromJsonAsync<OrderResponse>(JsonOpts.Default);
    }

    public Task<JsonElement?> GetAdminStatsAsync() =>
        _http.GetFromJsonAsync<JsonElement?>("api/v1/admin/stats", JsonOpts.Default);

    public Task<DashboardDto?> GetDashboardAsync(string preset = "last_30_days") =>
        _http.GetFromJsonAsync<DashboardDto>($"api/v1/admin/reports/dashboard?preset={preset}", JsonOpts.Default);

    public Task<SalesReportDto?> GetSalesReportAsync(string preset = "today") =>
        _http.GetFromJsonAsync<SalesReportDto>($"api/v1/admin/reports/sales?preset={preset}", JsonOpts.Default);

    public Task<List<TopProductDto>?> GetTopProductsAsync(string preset = "last_30_days", int limit = 10) =>
        _http.GetFromJsonAsync<List<TopProductDto>>($"api/v1/admin/reports/top-products?preset={preset}&limit={limit}", JsonOpts.Default);

    public async Task<AiChatResponse?> ChatAsync(string message)
    {
        var res = await _http.PostAsJsonAsync("api/v1/admin/ai/chat", new { message }, JsonOpts.Default);
        if (!res.IsSuccessStatusCode) return null;
        return await res.Content.ReadFromJsonAsync<AiChatResponse>(JsonOpts.Default);
    }
}
