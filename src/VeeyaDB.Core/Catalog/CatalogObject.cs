namespace VeeyaDB.Core;

/// <summary>
/// 目录缓存里的表或视图。
/// </summary>
public sealed class CatalogObject
{
    /// <summary>英文名。</summary>
    public required string Name { get; init; }

    /// <summary>模式。没有模式的库为空。</summary>
    public string Schema { get; init; } = string.Empty;

    /// <summary>中文名或注释。</summary>
    public string Comment { get; init; } = string.Empty;

    /// <summary>表或视图。</summary>
    public CatalogObjectKind Kind { get; init; }
}
