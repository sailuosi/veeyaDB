namespace VeeyaDB.Core;

/// <summary>
/// 一条保存在配置库中的查询脚本。
/// </summary>
public sealed class QueryDocument
{
    /// <summary>主键。</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>所属连接位。可为空，表示跟随左侧树选中。</summary>
    public string? ConnectionId { get; set; }

    /// <summary>该标签默认使用的数据库名。可为空。</summary>
    public string? DatabaseName { get; set; }

    /// <summary>自定义页签标题。为空时界面用 SQL 首行摘要。</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>SQL 文本。</summary>
    public string SqlText { get; set; } = string.Empty;

    /// <summary>是否仍在界面中打开。</summary>
    public bool IsOpen { get; set; } = true;

    /// <summary>标签顺序。</summary>
    public int SortOrder { get; set; }

    /// <summary>最近更新时间，UTC。</summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
