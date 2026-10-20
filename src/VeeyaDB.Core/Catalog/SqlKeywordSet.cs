using VeeyaDB.Basis;

namespace VeeyaDB.Core;

/// <summary>
/// 按方言提供 SQL 关键字。
/// </summary>
public static class SqlKeywordSet
{
    private static readonly string[] Common =
    [
        "SELECT", "FROM", "WHERE", "AND", "OR", "NOT", "IN", "EXISTS", "BETWEEN", "LIKE", "IS", "NULL",
        "AS", "ON", "JOIN", "INNER", "LEFT", "RIGHT", "FULL", "OUTER", "CROSS",
        "GROUP", "BY", "HAVING", "ORDER", "ASC", "DESC", "DISTINCT", "ALL", "UNION", "EXCEPT", "INTERSECT",
        "INSERT", "INTO", "VALUES", "UPDATE", "SET", "DELETE", "CREATE", "ALTER", "DROP", "TABLE", "VIEW", "INDEX",
        "PRIMARY", "KEY", "FOREIGN", "REFERENCES", "CONSTRAINT", "DEFAULT", "CHECK",
        "CASE", "WHEN", "THEN", "ELSE", "END", "WITH", "OVER", "PARTITION",
        "COUNT", "SUM", "AVG", "MIN", "MAX", "CAST", "COALESCE", "NULLIF",
        "BEGIN", "COMMIT", "ROLLBACK", "TRANSACTION", "EXPLAIN"
    ];

    private static readonly string[] SqlServer =
    [
        "TOP", "OFFSET", "FETCH", "NEXT", "ROWS", "ONLY", "OUTPUT", "INTO", "MERGE", "USING", "MATCHED",
        "NOLOCK", "HOLDLOCK", "IDENTITY", "GETDATE", "GETUTCDATE", "ISNULL", "NVARCHAR", "VARCHAR", "DATETIME2"
    ];

    private static readonly string[] MySql =
    [
        "LIMIT", "OFFSET", "REPLACE", "IGNORE", "DUPLICATE", "AUTO_INCREMENT", "NOW", "IFNULL",
        "UNSIGNED", "ENGINE", "CHARSET", "COLLATE"
    ];

    private static readonly string[] PostgreSql =
    [
        "LIMIT", "OFFSET", "RETURNING", "ILIKE", "SIMILAR", "TRUE", "FALSE", "SERIAL", "BIGSERIAL",
        "JSONB", "JSON", "ARRAY", "LATERAL", "DISTINCT", "ON"
    ];

    private static readonly string[] Sqlite =
    [
        "LIMIT", "OFFSET", "REPLACE", "IGNORE", "ABORT", "FAIL", "ROLLBACK", "GLOB", "IFNULL", "COALESCE",
        "AUTOINCREMENT", "WITHOUT", "ROWID"
    ];

    /// <summary>返回该方言下应参与补全的关键字（去重，大写）。</summary>
    public static IReadOnlyList<string> For(DatabaseKind kind)
    {
        IEnumerable<string> extra = kind switch
        {
            DatabaseKind.SqlServer => SqlServer,
            DatabaseKind.MySql => MySql,
            DatabaseKind.PostgreSql => PostgreSql,
            DatabaseKind.Sqlite => Sqlite,
            _ => []
        };

        return Common.Concat(extra)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(item => item, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
