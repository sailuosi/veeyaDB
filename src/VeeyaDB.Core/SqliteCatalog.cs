using VeeyaDB.Basis;

namespace VeeyaDB.Core;

/// <summary>SQLite 目录。系统表没有稳定的中文名、行数和占用空间。</summary>
public sealed class SqliteCatalog : ICatalog
{
    /// <inheritdoc />
    public DatabaseKind Kind => DatabaseKind.Sqlite;

    /// <inheritdoc />
    public string TablesSql(string? schema) => """
        SELECT name
        FROM sqlite_master
        WHERE type = 'table' AND name NOT LIKE 'sqlite_%'
        ORDER BY name
        """;

    /// <inheritdoc />
    public TableNode ReadTable(object[] row) => new()
    {
        Name = Convert.ToString(row[0]) ?? string.Empty
    };
}
