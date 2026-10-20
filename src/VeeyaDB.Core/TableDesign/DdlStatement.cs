namespace VeeyaDB.Core;

/// <summary>
/// 表设计差异生成的一条 DDL。
/// </summary>
public sealed class DdlStatement
{
    /// <summary>意图说明，展示在确认框注释中。</summary>
    public required string Intent { get; init; }

    /// <summary>要执行的 SQL。</summary>
    public required string Sql { get; init; }
}
