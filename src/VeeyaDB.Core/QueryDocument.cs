namespace VeeyaDB.Core;

/// <summary>
/// 一条保存在配置库中的查询脚本。
/// </summary>
public sealed class QueryDocument
{
    /// <summary>主键。</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>所属连接位。可为空。</summary>
    public string? ConnectionId { get; set; }

    /// <summary>SQL 文本。</summary>
    public string SqlText { get; set; } = string.Empty;

    /// <summary>是否仍在界面中打开。</summary>
    public bool IsOpen { get; set; } = true;

    /// <summary>标签顺序。</summary>
    public int SortOrder { get; set; }

    /// <summary>最近更新时间，UTC。</summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
