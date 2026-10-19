using VeeyaDB.Basis;

namespace VeeyaDB.Core;

/// <summary>SQL Server 目录。</summary>
public sealed class SqlServerCatalog : ICatalog
{
    /// <inheritdoc />
    public DatabaseKind Kind => DatabaseKind.SqlServer;

    /// <inheritdoc />
    public string TablesSql(string? schema) => """
        SELECT s.name, t.name,
               CAST(ep.value AS nvarchar(4000)),
               SUM(p.rows),
               SUM(a.total_pages) * 8192
        FROM sys.tables t
        INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
        INNER JOIN sys.indexes i ON i.object_id = t.object_id AND i.index_id IN (0, 1)
        INNER JOIN sys.partitions p ON p.object_id = t.object_id AND p.index_id = i.index_id
        INNER JOIN sys.allocation_units a ON a.container_id = p.partition_id
        LEFT JOIN sys.extended_properties ep
            ON ep.major_id = t.object_id AND ep.minor_id = 0 AND ep.name = N'MS_Description'
        GROUP BY s.name, t.name, CAST(ep.value AS nvarchar(4000))
        ORDER BY s.name, t.name
        """;

    /// <inheritdoc />
    public TableNode ReadTable(object[] row) => new()
    {
        Schema = Convert.ToString(row[0]) ?? string.Empty,
        Name = Convert.ToString(row[1]) ?? string.Empty,
        Comment = Convert.ToString(row[2]) ?? string.Empty,
        RowCount = ToLong(row[3]),
        RowCountEstimated = false,
        SizeBytes = ToLong(row[4])
    };

    internal static long? ToLong(object? value) =>
        value is null || value is DBNull ? null : Convert.ToInt64(value);
}
