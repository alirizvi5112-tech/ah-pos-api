using FastFoodPOS.API.DataAccess;
using FastFoodPOS.API.Dtos;
using FastFoodPOS.API.Helpers;
using FastFoodPOS.API.Models;

namespace FastFoodPOS.API.Services;

public class OrderService
{
    private static readonly HashSet<string> ValidStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "pending", "confirmed", "preparing", "ready", "completed", "cancelled"
    };

    private readonly OrderDAL _orderDal;
    private readonly ProductDAL _productDal;
    private readonly EmailService _emailService;
    private readonly ILogger<OrderService> _logger;

    public OrderService(
        OrderDAL orderDal,
        ProductDAL productDal,
        EmailService emailService,
        ILogger<OrderService> logger)
    {
        _orderDal = orderDal;
        _productDal = productDal;
        _emailService = emailService;
        _logger = logger;
    }

    public Task<List<Order>> GetAllAsync() => _orderDal.GetAllAsync();
    public Task<List<Order>> GetKitchenActiveAsync() => _orderDal.GetKitchenActiveAsync();

    public async Task<Order> GetByIdAsync(int id) =>
        await _orderDal.GetByIdAsync(id) ?? throw new KeyNotFoundException($"Order {id} not found.");

    public async Task<Order> CreateAsync(OrderCreateDto dto)
    {
        if (dto.Items == null || dto.Items.Count == 0)
            throw new ArgumentException("Order must contain at least one item.");

        var email = string.IsNullOrWhiteSpace(dto.CustomerEmail) ? null : dto.CustomerEmail.Trim().ToLowerInvariant();
        if (email != null && !_emailService.IsValidEmail(email))
            throw new ArgumentException("Please enter a valid customer email address.");

        decimal subtotalRaw = 0;
        var lineItems = new List<(int ProductId, int Quantity, decimal Price)>();
        var receiptLines = new List<(string Name, int Quantity, decimal Price, decimal LineTotal)>();

        foreach (var item in dto.Items)
        {
            var product = await _productDal.GetByIdAsync(item.ProductId)
                ?? throw new KeyNotFoundException($"Product {item.ProductId} not found.");
            var line = product.Price * item.Quantity;
            subtotalRaw += line;
            lineItems.Add((product.Id, item.Quantity, product.Price));
            receiptLines.Add((product.Name, item.Quantity, product.Price, line));
        }

        if (subtotalRaw <= 0)
            throw new ArgumentException("Order total must be greater than zero.");

        var tax = GSTCalculator.Calculate(subtotalRaw);
        var order = new Order
        {
            OrderNumber = await _orderDal.GenerateOrderNumberAsync(),
            Subtotal = tax.Subtotal,
            GstAmount = tax.GstAmount,
            TotalAmount = tax.Total,
            Status = "pending",
            PaymentMethod = string.IsNullOrWhiteSpace(dto.PaymentMethod) ? "cash" : dto.PaymentMethod.Trim().ToLowerInvariant(),
            OrderType = string.IsNullOrWhiteSpace(dto.OrderType) ? "dine-in" : dto.OrderType.Trim().ToLowerInvariant(),
            CustomerName = string.IsNullOrWhiteSpace(dto.CustomerName) ? null : dto.CustomerName.Trim(),
            CustomerEmail = email,
            CreatedDate = DateTime.UtcNow
        };

        order = await _orderDal.InsertAsync(order, lineItems);
        _logger.LogInformation("Order {OrderNumber} created (id={OrderId})", order.OrderNumber, order.Id);

        if (!string.IsNullOrWhiteSpace(order.CustomerEmail))
        {
            var (sent, error) = await _emailService.SendOrderReceiptAsync(order.CustomerEmail, order, receiptLines);
            order.EmailSent = sent;
            order.EmailError = error;
            if (!sent)
                _logger.LogWarning("Order {OrderNumber} created but email failed: {Error}", order.OrderNumber, error);
        }

        return order;
    }

    public async Task<Order> SendReceiptEmailAsync(int orderId, string? emailOverride)
    {
        var order = await GetByIdAsync(orderId);
        var to = string.IsNullOrWhiteSpace(emailOverride)
            ? order.CustomerEmail
            : emailOverride.Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(to))
            throw new ArgumentException("A recipient email address is required.");

        if (!_emailService.IsValidEmail(to))
            throw new ArgumentException("Please enter a valid recipient email address.");

        // Reload line items for receipt body
        if (order.Items == null || order.Items.Count == 0)
            order = await GetByIdAsync(orderId);

        var receiptLines = order.Items.Select(i => (
            Name: string.IsNullOrWhiteSpace(i.ProductName) ? $"Product #{i.ProductId}" : i.ProductName!,
            Quantity: i.Quantity,
            Price: i.Price,
            LineTotal: i.Price * i.Quantity
        ));

        _logger.LogInformation("Resend/send email requested for order {OrderNumber}", order.OrderNumber);
        var (sent, error) = await _emailService.SendOrderReceiptAsync(to, order, receiptLines);
        order.CustomerEmail ??= to;
        order.EmailSent = sent;
        order.EmailError = error;

        if (!sent)
            throw new InvalidOperationException(error ?? "Unable to send the email right now.");

        return order;
    }

    public async Task<Order> UpdateStatusAsync(int id, string status)
    {
        if (!ValidStatuses.Contains(status))
            throw new ArgumentException($"Invalid status. Allowed: {string.Join(", ", ValidStatuses)}");
        return await _orderDal.UpdateStatusAsync(id, status.ToLowerInvariant())
            ?? throw new KeyNotFoundException($"Order {id} not found.");
    }
}
