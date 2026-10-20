namespace VeeyaDB.Core;

/// <summary>
/// 一条补全建议。
/// </summary>
public sealed class CompletionItem
{
    /// <summary>种类。</summary>
    public required CompletionItemKind Kind { get; init; }

    /// <summary>插入到编辑器的文本。</summary>
    public required string InsertText { get; init; }

    /// <summary>列表中显示的文本。</summary>
    public required string DisplayText { get; init; }

    /// <summary>描述：中文名、类型等。</summary>
    public string Description { get; init; } = string.Empty;
}
