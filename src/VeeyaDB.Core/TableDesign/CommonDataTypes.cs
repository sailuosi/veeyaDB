using VeeyaDB.Basis;

namespace VeeyaDB.Core;

/// <summary>
/// 各库常用数据类型，供设计页下拉；仍允许手写。
/// </summary>
public static class CommonDataTypes
{
    /// <summary>返回该库常用类型列表。</summary>
    public static IReadOnlyList<string> For(DatabaseKind kind) => kind switch
    {
        DatabaseKind.SqlServer =>
        [
            "int", "bigint", "smallint", "tinyint", "bit",
            "decimal(18,2)", "numeric(18,2)", "float", "real", "money",
            "varchar(50)", "nvarchar(50)", "varchar(max)", "nvarchar(max)", "char(10)", "nchar(10)",
            "datetime", "datetime2", "date", "time", "uniqueidentifier", "varbinary(max)"
        ],
        DatabaseKind.MySql =>
        [
            "int", "bigint", "smallint", "tinyint", "bit(1)",
            "decimal(18,2)", "double", "float",
            "varchar(50)", "char(10)", "text", "longtext",
            "datetime", "timestamp", "date", "time", "json", "blob"
        ],
        DatabaseKind.PostgreSql =>
        [
            "integer", "bigint", "smallint", "boolean",
            "numeric(18,2)", "double precision", "real",
            "character varying(50)", "character(10)", "text",
            "timestamp without time zone", "timestamptz", "date", "time", "uuid", "bytea", "jsonb"
        ],
        DatabaseKind.Sqlite =>
        [
            "INTEGER", "REAL", "TEXT", "BLOB", "NUMERIC"
        ],
        _ => ["TEXT"]
    };
}
