using VeeyaDB.Basis;

namespace VeeyaDB.Core;

/// <summary>
/// 按数据库读取表清单的目录适配器。
/// </summary>
public interface ICatalog
{
    /// <summary>对应的数据库种类。</summary>
    DatabaseKind Kind { get; }

    /// <summary>列出指定库中表的 SQL。schema 为空时使用会话当前库。</summary>
    string TablesSql(string? schema);

    /// <summary>把目录查询的一行映射为表节点。</summary>
    TableNode ReadTable(object[] row);
}

/// <summary>
/// 按种类取得目录适配器。
/// </summary>
public static class Catalogs
{
    private static readonly ICatalog[] All =
    [
        new SqlServerCatalog(),
        new MySqlCatalog(),
        new PostgreSqlCatalog(),
        new SqliteCatalog()
    ];

    /// <summary>取得适配器。</summary>
    public static ICatalog For(DatabaseKind kind) =>
        All.First(item => item.Kind == kind);
}
