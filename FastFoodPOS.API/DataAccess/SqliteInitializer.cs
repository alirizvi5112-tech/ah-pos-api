using Microsoft.Data.Sqlite;

namespace FastFoodPOS.API.DataAccess;

/// <summary>
/// Ensures the SQLite database file, schema, and optional seed data exist at startup.
/// </summary>
public static class SqliteInitializer
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<DatabaseConnection>();
        var env = services.GetRequiredService<IHostEnvironment>();

        var dataDir = Path.Combine(env.ContentRootPath, "Data");
        Directory.CreateDirectory(dataDir);

        EnsureDbDirectory(db.ConnectionString, env.ContentRootPath);

        var schemaPath = Path.Combine(env.ContentRootPath, "Data", "sqlite", "schema.sql");
        if (!File.Exists(schemaPath))
            throw new FileNotFoundException($"SQLite schema not found at '{schemaPath}'.");

        await using var conn = db.CreateConnection();
        await conn.OpenAsync();

        await using (var pragma = conn.CreateCommand())
        {
            pragma.CommandText = "PRAGMA foreign_keys = ON;";
            await pragma.ExecuteNonQueryAsync();
        }

        await ExecuteSqlFileAsync(conn, schemaPath);

        await using var countCmd = conn.CreateCommand();
        countCmd.CommandText = "SELECT COUNT(*) FROM categories;";
        var count = Convert.ToInt32(await countCmd.ExecuteScalarAsync());
        if (count == 0)
        {
            var seedPath = Path.Combine(env.ContentRootPath, "Data", "sqlite", "seed.sql");
            if (File.Exists(seedPath))
                await ExecuteSqlFileAsync(conn, seedPath);
        }
    }

    private static void EnsureDbDirectory(string connectionString, string contentRoot)
    {
        // Parse "Data Source=..." from the connection string.
        var dataSource = connectionString
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(p => p.Split('=', 2))
            .Where(p => p.Length == 2 && p[0].Equals("Data Source", StringComparison.OrdinalIgnoreCase))
            .Select(p => p[1])
            .FirstOrDefault();

        if (string.IsNullOrWhiteSpace(dataSource))
            return;

        var dbPath = Path.IsPathRooted(dataSource)
            ? dataSource
            : Path.GetFullPath(Path.Combine(contentRoot, dataSource));

        var dir = Path.GetDirectoryName(dbPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
    }

    private static async Task ExecuteSqlFileAsync(SqliteConnection conn, string path)
    {
        var sql = await File.ReadAllTextAsync(path);
        foreach (var statement in SplitStatements(sql))
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = statement;
            await cmd.ExecuteNonQueryAsync();
        }
    }

    /// <summary>
    /// Splits a SQL script on semicolons while respecting single-quoted string literals.
    /// SQLite scripts do not use GO batch separators.
    /// </summary>
    private static IEnumerable<string> SplitStatements(string sql)
    {
        var statements = new List<string>();
        var current = new System.Text.StringBuilder();
        var inString = false;

        for (var i = 0; i < sql.Length; i++)
        {
            var c = sql[i];

            if (c == '\'')
            {
                current.Append(c);
                // Escaped quote '' inside a string
                if (inString && i + 1 < sql.Length && sql[i + 1] == '\'')
                {
                    current.Append(sql[++i]);
                    continue;
                }
                inString = !inString;
                continue;
            }

            if (c == ';' && !inString)
            {
                var stmt = current.ToString().Trim();
                current.Clear();
                if (IsExecutable(stmt))
                    statements.Add(stmt);
                continue;
            }

            current.Append(c);
        }

        var tail = current.ToString().Trim();
        if (IsExecutable(tail))
            statements.Add(tail);

        return statements;
    }

    private static bool IsExecutable(string statement)
    {
        if (string.IsNullOrWhiteSpace(statement))
            return false;

        // Skip comment-only blocks
        var lines = statement.Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && !l.StartsWith("--", StringComparison.Ordinal));
        return lines.Any();
    }
}
