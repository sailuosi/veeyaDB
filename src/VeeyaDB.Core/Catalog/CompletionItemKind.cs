namespace VeeyaDB.Core;

/// <summary>
/// 补全条目种类。
/// </summary>
public enum CompletionItemKind
{
    /// <summary>SQL 关键字。</summary>
    Keyword,

    /// <summary>表。</summary>
    Table,

    /// <summary>视图。</summary>
    View,

    /// <summary>列。</summary>
    Column
}
