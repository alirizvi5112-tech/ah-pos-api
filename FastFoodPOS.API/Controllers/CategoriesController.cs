using FastFoodPOS.API.Dtos;
using FastFoodPOS.API.Models;
using FastFoodPOS.API.Services;
using Microsoft.AspNetCore.Mvc;

namespace FastFoodPOS.API.Controllers;

[ApiController]
[Route("api/v1/categories")]
public class CategoriesController : ControllerBase
{
    private readonly CategoryService _service;
    public CategoriesController(CategoryService service) => _service = service;

    [HttpGet]
    public async Task<IActionResult> GetAll() => Ok((await _service.GetAllAsync()).Select(Map));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CategoryCreateDto dto)
    {
        try
        {
            var cat = await _service.CreateAsync(dto);
            return CreatedAtAction(nameof(GetAll), Map(cat));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { detail = ex.Message });
        }
    }

    [HttpPut("{categoryId:int}")]
    public async Task<IActionResult> Update(int categoryId, [FromBody] CategoryUpdateDto dto)
    {
        try { return Ok(Map(await _service.UpdateAsync(categoryId, dto))); }
        catch (KeyNotFoundException ex) { return NotFound(new { detail = ex.Message }); }
        catch (ArgumentException ex) { return BadRequest(new { detail = ex.Message }); }
    }

    [HttpDelete("{categoryId:int}")]
    public async Task<IActionResult> Delete(int categoryId)
    {
        try
        {
            await _service.DeleteAsync(categoryId);
            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { detail = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { detail = ex.Message });
        }
    }

    private static object Map(Category c) => new { id = c.Id, name = c.Name, image = c.Image };
}
