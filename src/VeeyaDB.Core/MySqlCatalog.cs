using VeeyaDB.Basis;

namespace VeeyaDB.Core;

/// <summary>MySQL 目录。</summary>
public sealed class MySqlCatalog : ICatalog
{
    /// <inheritdoc />
    public DatabaseKind Kind => DatabaseKind.MySql;

    /// <summary>列出服务器上的数据库。</summary>
    public const string DatabaseListSql = """
        SELECT schema_name
        FROM information_schema.schemata
        ORDER BY schema_name
        """;

    /// <inheritdoc />
    public string TablesSql(string? schema)
    {
        var schemaSql = string.IsNullOrWhiteSpace(schema)
            ? "DATABASE()"
            : "'" + schema.Replace("'", "''", StringComparison.Ordinal) + "'";
        return $"""
            SELECT table_name, table_comment, table_rows, data_length + index_length
            FROM information_schema.tables
            WHERE table_schema = {schemaSql} AND table_type = 'BASE TABLE'
            ORDER BY table_name
            """;
    }

    /// <inheritdoc />
    public TableNode ReadTable(object[] row) => new()
    {
        Name = Convert.ToString(row[0]) ?? string.Empty,
        Comment = Convert.ToString(row[1]) ?? string.Empty,
        RowCount = SqlServerCatalog.ToLong(row[2]),
        RowCountEstimated = true,
        SizeBytes = SqlServerCatalog.ToLong(row[3])
    };
}
