using FastFoodPOS.API.Services;
using Microsoft.AspNetCore.Mvc;

namespace FastFoodPOS.API.Controllers;

[ApiController]
[Route("api/v1/kitchen")]
public class KitchenController : ControllerBase
{
    private readonly OrderService _orders;
    public KitchenController(OrderService orders) => _orders = orders;

    [HttpGet("active")]
    public async Task<IActionResult> Active() =>
        Ok((await _orders.GetKitchenActiveAsync()).Select(o => new
        {
            id = o.Id,
            order_number = o.OrderNumber,
            total_amount = o.TotalAmount,
            status = o.Status,
            created_date = o.CreatedDate,
            items = o.Items.Select(i => new
            {
                id = i.Id,
                product_id = i.ProductId,
                product_name = i.ProductName,
                quantity = i.Quantity,
                price = i.Price
            })
        }));
}
