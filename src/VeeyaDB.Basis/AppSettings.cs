namespace VeeyaDB.Basis;

/// <summary>
/// 记在配置库中的通用设置。
/// </summary>
public sealed class AppSettings
{
    /// <summary>表节点附加信息。</summary>
    public TableNodeExtra TableNodeExtra { get; set; } = TableNodeExtra.RowCount;

    /// <summary>结果列名显示方式。</summary>
    public ColumnHeaderMode ColumnHeaderMode { get; set; } = ColumnHeaderMode.English;

    /// <summary>取数方式。</summary>
    public ResultFetchMode FetchMode { get; set; } = ResultFetchMode.Page;

    /// <summary>翻页时的页大小。</summary>
    public int PageSize { get; set; } = 100;

    /// <summary>前 n 条的 n。</summary>
    public int TopN { get; set; } = 100;

    /// <summary>是否允许没有 WHERE 的 UPDATE 和 DELETE。</summary>
    public bool AllowUnconditionalWrite { get; set; }

    /// <summary>命令超时，单位秒。</summary>
    public int CommandTimeoutSeconds { get; set; } = 30;

    /// <summary>编辑器字号。</summary>
    public double EditorFontSize { get; set; } = 14;
}
