using FastFoodPOS.API.Dtos;
using FastFoodPOS.API.Models;
using FastFoodPOS.API.Services;
using Microsoft.AspNetCore.Mvc;

namespace FastFoodPOS.API.Controllers;

[ApiController]
[Route("api/v1/products")]
public class ProductsController : ControllerBase
{
    private readonly ProductService _service;
    public ProductsController(ProductService service) => _service = service;

    [HttpGet]
    public async Task<IActionResult> GetAll() => Ok((await _service.GetAllAsync()).Select(Map));

    [HttpGet("category/{categoryId:int}")]
    public async Task<IActionResult> ByCategory(int categoryId) =>
        Ok((await _service.GetByCategoryAsync(categoryId)).Select(Map));

    [HttpGet("{productId:int}")]
    public async Task<IActionResult> Get(int productId)
    {
        try { return Ok(Map(await _service.GetByIdAsync(productId))); }
        catch (KeyNotFoundException ex) { return NotFound(new { detail = ex.Message }); }
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] ProductCreateDto dto)
    {
        var p = await _service.CreateAsync(dto);
        return StatusCode(201, Map(p));
    }

    [HttpPut("{productId:int}")]
    public async Task<IActionResult> Update(int productId, [FromBody] ProductUpdateDto dto)
    {
        try { return Ok(Map(await _service.UpdateAsync(productId, dto))); }
        catch (KeyNotFoundException ex) { return NotFound(new { detail = ex.Message }); }
    }

    [HttpDelete("{productId:int}")]
    public async Task<IActionResult> Delete(int productId)
    {
        try { await _service.DeleteAsync(productId); return NoContent(); }
        catch (KeyNotFoundException ex) { return NotFound(new { detail = ex.Message }); }
    }

    private static object Map(Product p) => new
    {
        id = p.Id,
        category_id = p.CategoryId,
        name = p.Name,
        description = p.Description,
        large_image = p.LargeImage,
        small_image = p.SmallImage,
        price = p.Price
    };
}
