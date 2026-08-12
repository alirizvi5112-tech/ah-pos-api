using FastFoodPOS.API.Models;
using Microsoft.Data.Sqlite;

namespace FastFoodPOS.API.DataAccess;

public class ProductDAL
{
    private readonly DatabaseConnection _db;

    public ProductDAL(DatabaseConnection db) => _db = db;

    public async Task<List<Product>> GetAllAsync()
    {
        var list = new List<Product>();
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var cmd = new SqliteCommand(SqlQueries.Products_GetAll, conn);
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            list.Add(Map(reader));
        return list;
    }

    public async Task<List<Product>> GetByCategoryAsync(int categoryId)
    {
        var list = new List<Product>();
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var cmd = new SqliteCommand(SqlQueries.Products_GetByCategory, conn);
        cmd.Parameters.AddWithValue("@category_id", categoryId);
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            list.Add(Map(reader));
        return list;
    }

    public async Task<Product?> GetByIdAsync(int id)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var cmd = new SqliteCommand(SqlQueries.Products_GetById, conn);
        cmd.Parameters.AddWithValue("@id", id);
        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? Map(reader) : null;
    }

    public async Task<Product> InsertAsync(Product product)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var cmd = new SqliteCommand(SqlQueries.Products_Insert, conn);
        AddParams(cmd, product);
        await using var reader = await cmd.ExecuteReaderAsync();
        await reader.ReadAsync();
        return Map(reader);
    }

    public async Task<Product?> UpdateAsync(int id, Product product)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var cmd = new SqliteCommand(SqlQueries.Products_Update, conn);
        cmd.Parameters.AddWithValue("@id", id);
        AddParams(cmd, product);
        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? Map(reader) : null;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var cmd = new SqliteCommand(SqlQueries.Products_Delete, conn);
        cmd.Parameters.AddWithValue("@id", id);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    private static void AddParams(SqliteCommand cmd, Product p)
    {
        cmd.Parameters.AddWithValue("@category_id", p.CategoryId);
        cmd.Parameters.AddWithValue("@name", p.Name);
        cmd.Parameters.AddWithValue("@description", (object?)p.Description ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@large_image", (object?)p.LargeImage ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@small_image", (object?)p.SmallImage ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@price", p.Price);
    }

    private static Product Map(SqliteDataReader r) => new()
    {
        Id = r.GetInt32(0),
        CategoryId = r.GetInt32(1),
        Name = r.GetString(2),
        Description = r.IsDBNull(3) ? null : r.GetString(3),
        LargeImage = r.IsDBNull(4) ? null : r.GetString(4),
        SmallImage = r.IsDBNull(5) ? null : r.GetString(5),
        Price = Convert.ToDecimal(r.GetValue(6))
    };
}
