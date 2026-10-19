namespace VeeyaDB.Core;

/// <summary>
/// 结构树上的一张表。
/// </summary>
public sealed class TableNode
{
    /// <summary>英文名。</summary>
    public required string Name { get; init; }

    /// <summary>模式。没有模式的库为空。</summary>
    public string Schema { get; init; } = string.Empty;

    /// <summary>中文名。</summary>
    public string Comment { get; init; } = string.Empty;

    /// <summary>数据量。未知时为空。</summary>
    public long? RowCount { get; init; }

    /// <summary>数据量是否为估算。</summary>
    public bool RowCountEstimated { get; init; }

    /// <summary>占用空间，字节。未知时为空。</summary>
    public long? SizeBytes { get; init; }
}
