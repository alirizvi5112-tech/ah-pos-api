using Microsoft.Data.Sqlite;

namespace FastFoodPOS.API.DataAccess;

/// <summary>
/// Central SQLite connection factory. All DAL classes must use this.
/// </summary>
public sealed class DatabaseConnection
{
    private readonly string _connectionString;

    public DatabaseConnection(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing from appsettings.json.");
    }

    public string ConnectionString => _connectionString;

    public SqliteConnection CreateConnection() => new(_connectionString);
}
