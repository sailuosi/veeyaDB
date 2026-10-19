namespace VeeyaDB.Core;

/// <summary>
/// 一次执行返回的一张结果表。
/// </summary>
public sealed class ResultTable
{
    /// <summary>列。</summary>
    public IReadOnlyList<ResultColumn> Columns { get; init; } = [];

    /// <summary>行。每行的长度与列数相同。</summary>
    public IReadOnlyList<IReadOnlyList<object?>> Rows { get; init; } = [];

    /// <summary>影响行数。查询为本批返回行数。</summary>
    public int AffectedRows { get; init; }

    /// <summary>耗时。</summary>
    public TimeSpan Elapsed { get; init; }

    /// <summary>是否按取数方式改写过。</summary>
    public bool Rewritten { get; init; }
}

/// <summary>
/// 结果列。
/// </summary>
public sealed class ResultColumn
{
    /// <summary>英文名。</summary>
    public required string Name { get; init; }

    /// <summary>中文名。没有注释时为空。</summary>
    public string Comment { get; init; } = string.Empty;
}
