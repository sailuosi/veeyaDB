using VeeyaDB.Basis;

namespace VeeyaDB.Core;

/// <summary>
/// 按取数方式改写单条 SELECT。无法识别时保持原语句。
/// </summary>
public static class FetchSql
{
    /// <summary>
    /// 改写结果。
    /// </summary>
    public static string Apply(string sql, DatabaseKind kind, ResultFetchMode mode, int page, int pageSize, int topN, out bool rewritten)
    {
        rewritten = false;
        if (mode == ResultFetchMode.All || !IsSingleSelect(sql))
        {
            return sql;
        }

        var take = mode == ResultFetchMode.TopN ? Math.Max(1, topN) : Math.Max(1, pageSize);
        var skip = mode == ResultFetchMode.Page ? Math.Max(0, page - 1) * take : 0;
        var body = sql.Trim().TrimEnd(';');
        rewritten = true;
        return kind == DatabaseKind.SqlServer
            ? $"SELECT * FROM ({body}) AS veeya_page ORDER BY (SELECT NULL) OFFSET {skip} ROWS FETCH NEXT {take} ROWS ONLY"
            : $"SELECT * FROM ({body}) AS veeya_page LIMIT {take} OFFSET {skip}";
    }

    private static bool IsSingleSelect(string sql)
    {
        var trimmed = sql.Trim().TrimEnd(';').TrimStart();
        return trimmed.StartsWith("SELECT", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("WITH", StringComparison.OrdinalIgnoreCase);
    }
}
