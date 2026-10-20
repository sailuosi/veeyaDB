using VeeyaDB.Basis;

namespace VeeyaDB.Core;

/// <summary>
/// 一次补全请求的输入。
/// </summary>
public sealed class SqlCompletionRequest
{
    /// <summary>完整脚本文本。</summary>
    public required string Text { get; init; }

    /// <summary>光标位置（0 起，插在该索引之前）。</summary>
    public required int Caret { get; init; }

    /// <summary>当前连接的数据库种类。</summary>
    public required DatabaseKind Kind { get; init; }

    /// <summary>当前库下已缓存的对象。</summary>
    public IReadOnlyList<CatalogObject> Objects { get; init; } = [];

    /// <summary>
    /// 已缓存列：键为表/视图名（可含 schema.table），不区分大小写。
    /// 点号上下文会优先查对应表；否则合并全部列。
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<ColumnNode>> ColumnsByObject { get; init; } =
        new Dictionary<string, IReadOnlyList<ColumnNode>>(StringComparer.OrdinalIgnoreCase);
}
