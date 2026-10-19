using VeeyaDB.Basis;

namespace VeeyaDB.Core;

/// <summary>PostgreSQL 目录。</summary>
public sealed class PostgreSqlCatalog : ICatalog
{
    /// <inheritdoc />
    public DatabaseKind Kind => DatabaseKind.PostgreSql;

    /// <inheritdoc />
    public string TablesSql(string? schema) => """
        SELECT n.nspname, c.relname, obj_description(c.oid), c.reltuples, pg_total_relation_size(c.oid)
        FROM pg_class c
        INNER JOIN pg_namespace n ON n.oid = c.relnamespace
        WHERE c.relkind = 'r' AND n.nspname NOT IN ('pg_catalog', 'information_schema')
        ORDER BY n.nspname, c.relname
        """;

    /// <inheritdoc />
    public TableNode ReadTable(object[] row) => new()
    {
        Schema = Convert.ToString(row[0]) ?? string.Empty,
        Name = Convert.ToString(row[1]) ?? string.Empty,
        Comment = Convert.ToString(row[2]) ?? string.Empty,
        RowCount = SqlServerCatalog.ToLong(row[3]),
        RowCountEstimated = true,
        SizeBytes = SqlServerCatalog.ToLong(row[4])
    };
}
