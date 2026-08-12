using FastFoodPOS.API.DataAccess;
using FastFoodPOS.API.Dtos;
using FastFoodPOS.API.Models;
using Microsoft.Data.Sqlite;

namespace FastFoodPOS.API.Services;

public class CategoryService
{
    private const string CannotDeleteWithProducts =
        "This category cannot be deleted because it contains products.";

    private readonly CategoryDAL _dal;
    public CategoryService(CategoryDAL dal) => _dal = dal;

    public Task<List<Category>> GetAllAsync() => _dal.GetAllAsync();

    public async Task<Category> GetByIdAsync(int id) =>
        await _dal.GetByIdAsync(id) ?? throw new KeyNotFoundException($"Category {id} not found.");

    public async Task<Category> CreateAsync(CategoryCreateDto dto)
    {
        var name = RequireName(dto.Name);
        var image = NormalizeImage(dto.Image);
        return await _dal.InsertAsync(name, image);
    }

    public async Task<Category> UpdateAsync(int id, CategoryUpdateDto dto)
    {
        var name = RequireName(dto.Name);
        var image = NormalizeImage(dto.Image);
        return await _dal.UpdateAsync(id, name, image)
            ?? throw new KeyNotFoundException($"Category {id} not found.");
    }

    public async Task DeleteAsync(int id)
    {
        if (await _dal.GetByIdAsync(id) is null)
            throw new KeyNotFoundException($"Category {id} not found.");

        if (await _dal.CountProductsByCategoryAsync(id) > 0)
            throw new InvalidOperationException(CannotDeleteWithProducts);

        try
        {
            if (!await _dal.DeleteAsync(id))
                throw new KeyNotFoundException($"Category {id} not found.");
        }
        catch (SqliteException)
        {
            // Safety net if products were added between check and delete (FK still enforced).
            throw new InvalidOperationException(CannotDeleteWithProducts);
        }
    }

    private static string RequireName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Category name is required.");
        return name.Trim();
    }

    private static string? NormalizeImage(string? image) =>
        string.IsNullOrWhiteSpace(image) ? null : image.Trim();
}
