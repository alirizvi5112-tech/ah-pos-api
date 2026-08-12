using FastFoodPOS.API.DataAccess;
using FastFoodPOS.API.Dtos;
using FastFoodPOS.API.Models;

namespace FastFoodPOS.API.Services;

public class ProductService
{
    private readonly ProductDAL _dal;
    public ProductService(ProductDAL dal) => _dal = dal;

    public Task<List<Product>> GetAllAsync() => _dal.GetAllAsync();
    public Task<List<Product>> GetByCategoryAsync(int categoryId) => _dal.GetByCategoryAsync(categoryId);
    public async Task<Product> GetByIdAsync(int id) =>
        await _dal.GetByIdAsync(id) ?? throw new KeyNotFoundException($"Product {id} not found.");

    public Task<Product> CreateAsync(ProductCreateDto dto) => _dal.InsertAsync(new Product
    {
        CategoryId = dto.CategoryId,
        Name = dto.Name.Trim(),
        Description = dto.Description,
        LargeImage = dto.LargeImage,
        SmallImage = dto.SmallImage,
        Price = dto.Price
    });

    public async Task<Product> UpdateAsync(int id, ProductUpdateDto dto) =>
        await _dal.UpdateAsync(id, new Product
        {
            CategoryId = dto.CategoryId,
            Name = dto.Name.Trim(),
            Description = dto.Description,
            LargeImage = dto.LargeImage,
            SmallImage = dto.SmallImage,
            Price = dto.Price
        }) ?? throw new KeyNotFoundException($"Product {id} not found.");

    public async Task DeleteAsync(int id)
    {
        if (!await _dal.DeleteAsync(id)) throw new KeyNotFoundException($"Product {id} not found.");
    }
}
