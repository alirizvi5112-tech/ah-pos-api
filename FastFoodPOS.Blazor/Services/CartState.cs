using FastFoodPOS.Blazor.Models;
using Microsoft.JSInterop;

namespace FastFoodPOS.Blazor.Services;

public class CartState
{
    private const string Key = "kiosk_cart";
    private readonly IJSRuntime _js;
    public List<CartItem> Items { get; private set; } = new();
    public event Action? OnChange;
    public const decimal TaxRate = 0.15m;

    public CartState(IJSRuntime js) => _js = js;

    public async Task LoadAsync()
    {
        try
        {
            var json = await _js.InvokeAsync<string?>("sessionStorage.getItem", Key);
            Items = string.IsNullOrEmpty(json)
                ? new List<CartItem>()
                : System.Text.Json.JsonSerializer.Deserialize<List<CartItem>>(json, JsonOpts.Default) ?? new();
        }
        catch { Items = new(); }
        OnChange?.Invoke();
    }

    public async Task AddAsync(CartItem item)
    {
        var existing = Items.FirstOrDefault(i => i.ProductId == item.ProductId && i.Size == item.Size);
        if (existing != null)
            existing.Quantity += item.Quantity;
        else
            Items.Add(item);
        await SaveAsync();
    }

    public async Task SetQuantityAsync(CartItem item, int qty)
    {
        if (qty <= 0) Items.Remove(item);
        else item.Quantity = qty;
        await SaveAsync();
    }

    public async Task RemoveAsync(CartItem item)
    {
        Items.Remove(item);
        await SaveAsync();
    }

    public async Task ClearAsync()
    {
        Items.Clear();
        await _js.InvokeVoidAsync("sessionStorage.removeItem", Key);
        OnChange?.Invoke();
    }

    public decimal Subtotal => Math.Round(Items.Sum(i => i.UnitPrice * i.Quantity), 2);
    public decimal Tax => Math.Round(Subtotal * TaxRate, 2);
    public decimal Total => Math.Round(Subtotal + Tax, 2);

    private async Task SaveAsync()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(Items, JsonOpts.Default);
        await _js.InvokeVoidAsync("sessionStorage.setItem", Key, json);
        OnChange?.Invoke();
    }
}

public class KioskSession
{
    private readonly IJSRuntime _js;
    public KioskSession(IJSRuntime js) => _js = js;

    public async Task SetAsync(string key, string value) =>
        await _js.InvokeVoidAsync("sessionStorage.setItem", key, value);

    public async Task<string?> GetAsync(string key) =>
        await _js.InvokeAsync<string?>("sessionStorage.getItem", key);

    public async Task RemoveAsync(string key) =>
        await _js.InvokeVoidAsync("sessionStorage.removeItem", key);
}
