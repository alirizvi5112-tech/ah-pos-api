using System.Text.RegularExpressions;
using FastFoodPOS.API.Models;
using Microsoft.Data.Sqlite;

namespace FastFoodPOS.API.DataAccess;

public class OrderDAL
{
    private readonly DatabaseConnection _db;

    public OrderDAL(DatabaseConnection db) => _db = db;

    public async Task<List<Order>> GetAllAsync()
    {
        var list = new List<Order>();
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var cmd = new SqliteCommand(SqlQueries.Orders_GetAll, conn);
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            list.Add(MapOrder(reader));
        return list;
    }

    public async Task<Order?> GetByIdAsync(int id, bool includeItems = true)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var cmd = new SqliteCommand(SqlQueries.Orders_GetById, conn);
        cmd.Parameters.AddWithValue("@id", id);
        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;
        var order = MapOrder(reader);
        await reader.CloseAsync();
        if (includeItems)
            order.Items = await GetItemsAsync(conn, id);
        return order;
    }

    public async Task<List<Order>> GetKitchenActiveAsync()
    {
        var list = new List<Order>();
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var cmd = new SqliteCommand(SqlQueries.Orders_GetKitchenActive, conn);
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            list.Add(MapOrder(reader));
        await reader.CloseAsync();

        foreach (var order in list)
            order.Items = await GetItemsAsync(conn, order.Id);
        return list;
    }

    public async Task<string> GenerateOrderNumberAsync()
    {
        var year = DateTime.UtcNow.Year;
        var prefix = $"ORD-{year}-";
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var cmd = new SqliteCommand(SqlQueries.Orders_NextNumber, conn);
        cmd.Parameters.AddWithValue("@prefix", prefix);
        var max = await cmd.ExecuteScalarAsync() as string;
        var maxSeq = 0;
        if (!string.IsNullOrEmpty(max))
        {
            var m = Regex.Match(max, @"^ORD-\d{4}-(\d+)$");
            if (m.Success) maxSeq = int.Parse(m.Groups[1].Value);
        }
        return $"{prefix}{(maxSeq + 1):D5}";
    }

    public async Task<Order> InsertAsync(Order order, List<(int ProductId, int Quantity, decimal Price)> items)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync();
        try
        {
            await using var cmd = new SqliteCommand(SqlQueries.Orders_Insert, conn, tx);
            cmd.Parameters.AddWithValue("@order_number", order.OrderNumber);
            cmd.Parameters.AddWithValue("@subtotal", order.Subtotal);
            cmd.Parameters.AddWithValue("@gst_amount", order.GstAmount);
            cmd.Parameters.AddWithValue("@total_amount", order.TotalAmount);
            cmd.Parameters.AddWithValue("@status", order.Status);
            cmd.Parameters.AddWithValue("@payment_method", (object?)order.PaymentMethod ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@order_type", (object?)order.OrderType ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@customer_name", (object?)order.CustomerName ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@customer_email", (object?)order.CustomerEmail ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@created_date", order.CreatedDate);
            var idObj = await cmd.ExecuteScalarAsync();
            order.Id = Convert.ToInt32(idObj);

            foreach (var item in items)
            {
                await using var itemCmd = new SqliteCommand(SqlQueries.OrderItems_Insert, conn, tx);
                itemCmd.Parameters.AddWithValue("@order_id", order.Id);
                itemCmd.Parameters.AddWithValue("@product_id", item.ProductId);
                itemCmd.Parameters.AddWithValue("@quantity", item.Quantity);
                itemCmd.Parameters.AddWithValue("@price", item.Price);
                await itemCmd.ExecuteNonQueryAsync();
            }

            await tx.CommitAsync();
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }

        return (await GetByIdAsync(order.Id))!;
    }

    public async Task<Order?> UpdateStatusAsync(int id, string status)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var cmd = new SqliteCommand(SqlQueries.Orders_UpdateStatus, conn);
        cmd.Parameters.AddWithValue("@id", id);
        cmd.Parameters.AddWithValue("@status", status);
        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;
        var order = MapOrder(reader);
        await reader.CloseAsync();
        order.Items = await GetItemsAsync(conn, id);
        return order;
    }

    public async Task<Dictionary<string, object>> GetAdminStatsAsync()
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var cmd = new SqliteCommand(SqlQueries.Admin_Stats, conn);
        await using var reader = await cmd.ExecuteReaderAsync();
        await reader.ReadAsync();
        return new Dictionary<string, object>
        {
            ["orders_today"] = reader.GetInt32(0),
            ["revenue_today"] = Convert.ToDecimal(reader.GetValue(1)),
            ["product_count"] = reader.GetInt32(2),
            ["category_count"] = reader.GetInt32(3)
        };
    }

    /// <summary>Generic query helper for reports/AI (read-only).</summary>
    public async Task<List<Dictionary<string, object?>>> QueryAsync(string sql, params (string Name, object? Value)[] parameters)
    {
        var rows = new List<Dictionary<string, object?>>();
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var cmd = new SqliteCommand(sql, conn);
        foreach (var (name, value) in parameters)
            cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < reader.FieldCount; i++)
                row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            rows.Add(row);
        }
        return rows;
    }

    private static async Task<List<OrderItem>> GetItemsAsync(SqliteConnection conn, int orderId)
    {
        var items = new List<OrderItem>();
        await using var cmd = new SqliteCommand(SqlQueries.Orders_GetItems, conn);
        cmd.Parameters.AddWithValue("@order_id", orderId);
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            items.Add(new OrderItem
            {
                Id = reader.GetInt32(0),
                OrderId = reader.GetInt32(1),
                ProductId = reader.GetInt32(2),
                Quantity = reader.GetInt32(3),
                Price = Convert.ToDecimal(reader.GetValue(4)),
                ProductName = reader.IsDBNull(5) ? null : reader.GetString(5)
            });
        }
        return items;
    }

    private static Order MapOrder(SqliteDataReader r) => new()
    {
        Id = r.GetInt32(0),
        OrderNumber = r.GetString(1),
        Subtotal = Convert.ToDecimal(r.GetValue(2)),
        GstAmount = Convert.ToDecimal(r.GetValue(3)),
        TotalAmount = Convert.ToDecimal(r.GetValue(4)),
        Status = r.GetString(5),
        PaymentMethod = r.IsDBNull(6) ? null : r.GetString(6),
        OrderType = r.IsDBNull(7) ? null : r.GetString(7),
        CustomerName = r.IsDBNull(8) ? null : r.GetString(8),
        CustomerEmail = r.IsDBNull(9) ? null : r.GetString(9),
        CreatedDate = Convert.ToDateTime(r.GetValue(10))
    };
}
