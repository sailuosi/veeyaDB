namespace VeeyaDB.Core;

/// <summary>
/// 一张表或视图上的列，供补全使用。
/// </summary>
public sealed class ColumnNode
{
    /// <summary>英文列名。</summary>
    public required string Name { get; init; }

    /// <summary>中文名或注释。</summary>
    public string Comment { get; init; } = string.Empty;

    /// <summary>数据库类型文本。</summary>
    public string DataType { get; init; } = string.Empty;
}
