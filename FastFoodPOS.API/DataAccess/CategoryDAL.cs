using FastFoodPOS.API.Models;
using Microsoft.Data.Sqlite;

namespace FastFoodPOS.API.DataAccess;

public class CategoryDAL
{
    private readonly DatabaseConnection _db;

    public CategoryDAL(DatabaseConnection db) => _db = db;

    public async Task<List<Category>> GetAllAsync()
    {
        var list = new List<Category>();
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var cmd = new SqliteCommand(SqlQueries.Categories_GetAll, conn);
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            list.Add(Map(reader));
        return list;
    }

    public async Task<Category?> GetByIdAsync(int id)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var cmd = new SqliteCommand(SqlQueries.Categories_GetById, conn);
        cmd.Parameters.AddWithValue("@id", id);
        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? Map(reader) : null;
    }

    public async Task<Category> InsertAsync(string name, string? image)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var cmd = new SqliteCommand(SqlQueries.Categories_Insert, conn);
        cmd.Parameters.AddWithValue("@name", name);
        cmd.Parameters.AddWithValue("@image", (object?)image ?? DBNull.Value);
        await using var reader = await cmd.ExecuteReaderAsync();
        await reader.ReadAsync();
        return Map(reader);
    }

    public async Task<Category?> UpdateAsync(int id, string name, string? image)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var cmd = new SqliteCommand(SqlQueries.Categories_Update, conn);
        cmd.Parameters.AddWithValue("@id", id);
        cmd.Parameters.AddWithValue("@name", name);
        cmd.Parameters.AddWithValue("@image", (object?)image ?? DBNull.Value);
        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? Map(reader) : null;
    }

    public async Task<int> CountProductsByCategoryAsync(int categoryId)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var cmd = new SqliteCommand(SqlQueries.Products_CountByCategory, conn);
        cmd.Parameters.AddWithValue("@category_id", categoryId);
        var result = await cmd.ExecuteScalarAsync();
        return Convert.ToInt32(result);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var cmd = new SqliteCommand(SqlQueries.Categories_Delete, conn);
        cmd.Parameters.AddWithValue("@id", id);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    private static Category Map(SqliteDataReader r) => new()
    {
        Id = r.GetInt32(0),
        Name = r.GetString(1),
        Image = r.IsDBNull(2) ? null : r.GetString(2)
    };
}
