namespace VeeyaDB.Basis;

/// <summary>
/// 查询结果的取数方式。
/// </summary>
public enum ResultFetchMode
{
    /// <summary>按页加载。</summary>
    Page,

    /// <summary>只取前 n 条。</summary>
    TopN,

    /// <summary>不追加行数限制。</summary>
    All
}
