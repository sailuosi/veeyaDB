namespace VeeyaDB.Basis;

/// <summary>
/// 查询结果列名的显示方式。
/// </summary>
public enum ColumnHeaderMode
{
    /// <summary>只显示英文名。</summary>
    English,

    /// <summary>英文名加中文名。</summary>
    EnglishAndComment,

    /// <summary>只显示中文名，没有中文名时回退英文名。</summary>
    Comment
}
