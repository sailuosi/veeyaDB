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
            "decimal", "numeric", "float", "real", "money",
            "varchar", "nvarchar", "char", "nchar", "text", "ntext",
            "datetime", "datetime2", "date", "time", "uniqueidentifier", "varbinary",
            "decimal(18,2)", "numeric(18,2)",
            "varchar(50)", "nvarchar(50)", "varchar(max)", "nvarchar(max)", "char(10)", "nchar(10)",
            "varbinary(max)"
        ],
        DatabaseKind.MySql =>
        [
            "int", "bigint", "smallint", "tinyint", "bit",
            "decimal", "double", "float",
            "varchar", "char", "text", "longtext", "mediumtext",
            "datetime", "timestamp", "date", "time", "json", "blob", "longblob",
            "bit(1)", "decimal(18,2)",
            "varchar(50)", "char(10)"
        ],
        DatabaseKind.PostgreSql =>
        [
            "integer", "bigint", "smallint", "boolean",
            "numeric", "double precision", "real",
            "character varying", "character", "text",
            "timestamp without time zone", "timestamptz", "date", "time", "uuid", "bytea", "jsonb",
            "numeric(18,2)",
            "character varying(50)", "character(10)"
        ],
        DatabaseKind.Sqlite =>
        [
            "INTEGER", "REAL", "TEXT", "BLOB", "NUMERIC",
            "VARCHAR", "NVARCHAR", "DECIMAL", "BOOLEAN", "DATETIME"
        ],
        _ => ["TEXT"]
    };
}
