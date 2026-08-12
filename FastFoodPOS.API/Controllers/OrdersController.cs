using FastFoodPOS.API.Dtos;
using FastFoodPOS.API.Models;
using FastFoodPOS.API.Services;
using Microsoft.AspNetCore.Mvc;

namespace FastFoodPOS.API.Controllers;

[ApiController]
[Route("api/v1/orders")]
public class OrdersController : ControllerBase
{
    private readonly OrderService _service;
    public OrdersController(OrderService service) => _service = service;

    [HttpGet]
    public async Task<IActionResult> GetAll() =>
        Ok((await _service.GetAllAsync()).Select(o => Map(o, false)));

    [HttpGet("kitchen/active")]
    public async Task<IActionResult> Kitchen() =>
        Ok((await _service.GetKitchenActiveAsync()).Select(o => Map(o, true)));

    [HttpGet("{orderId:int}")]
    public async Task<IActionResult> Get(int orderId)
    {
        try { return Ok(Map(await _service.GetByIdAsync(orderId), true)); }
        catch (KeyNotFoundException ex) { return NotFound(new { detail = ex.Message }); }
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] OrderCreateDto dto)
    {
        try
        {
            var order = await _service.CreateAsync(Normalize(dto));
            return StatusCode(201, Map(order, true));
        }
        catch (KeyNotFoundException ex) { return NotFound(new { detail = ex.Message }); }
        catch (ArgumentException ex) { return BadRequest(new { detail = ex.Message }); }
    }

    [HttpPut("{orderId:int}/status")]
    public async Task<IActionResult> Status(int orderId, [FromBody] OrderStatusUpdateDto dto)
    {
        try { return Ok(Map(await _service.UpdateStatusAsync(orderId, dto.Status), true)); }
        catch (KeyNotFoundException ex) { return NotFound(new { detail = ex.Message }); }
        catch (ArgumentException ex) { return BadRequest(new { detail = ex.Message }); }
    }

    /// <summary>Send or resend the order receipt email.</summary>
    [HttpPost("{orderId:int}/email")]
    public async Task<IActionResult> SendEmail(int orderId, [FromBody] OrderEmailRequestDto? dto)
    {
        try
        {
            var order = await _service.SendReceiptEmailAsync(orderId, dto?.Email);
            return Ok(Map(order, true));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { detail = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { detail = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            // SMTP / delivery failure — order still exists; client can show friendly message.
            return StatusCode(StatusCodes.Status502BadGateway, new { detail = ex.Message });
        }
    }

    private static OrderCreateDto Normalize(OrderCreateDto dto)
    {
        dto.CustomerName = string.IsNullOrWhiteSpace(dto.CustomerName) ? null : dto.CustomerName.Trim();
        dto.CustomerEmail = string.IsNullOrWhiteSpace(dto.CustomerEmail) ? null : dto.CustomerEmail.Trim();
        return dto;
    }

    private static object Map(Order o, bool includeItems) => new
    {
        id = o.Id,
        order_number = o.OrderNumber,
        subtotal = o.Subtotal,
        gst_amount = o.GstAmount,
        total_amount = o.TotalAmount,
        status = o.Status,
        payment_method = o.PaymentMethod,
        order_type = o.OrderType,
        customer_name = o.CustomerName,
        customer_email = o.CustomerEmail,
        created_date = o.CreatedDate,
        email_sent = o.EmailSent,
        email_error = o.EmailError,
        items = includeItems
            ? o.Items.Select(i => new
            {
                id = i.Id,
                product_id = i.ProductId,
                product_name = i.ProductName,
                quantity = i.Quantity,
                price = i.Price
            })
            : null
    };
}
