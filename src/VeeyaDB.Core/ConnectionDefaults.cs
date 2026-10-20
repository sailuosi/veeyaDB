using VeeyaDB.Basis;

namespace VeeyaDB.Core;

/// <summary>
/// 各数据库类型的常见默认值。表单与连接串共用。
/// </summary>
public static class ConnectionDefaults
{
    /// <summary>该类型的默认端口；SQLite 为 0。</summary>
    public static int DefaultPort(DatabaseKind kind) => kind switch
    {
        DatabaseKind.SqlServer => 1433,
        DatabaseKind.MySql => 3306,
        DatabaseKind.PostgreSql => 5432,
        _ => 0
    };

    /// <summary>端口大于 0 时用用户值，否则用类型默认端口。</summary>
    public static int ResolvePort(DatabaseKind kind, int port) =>
        port > 0 ? port : DefaultPort(kind);

    /// <summary>该类型常见默认账号；SQL Server / SQLite 为空。</summary>
    public static string DefaultUser(DatabaseKind kind) => kind switch
    {
        DatabaseKind.MySql => "root",
        DatabaseKind.PostgreSql => "postgres",
        _ => string.Empty
    };

    /// <summary>该类型常见默认库名。</summary>
    public static string DefaultDatabase(DatabaseKind kind) => kind switch
    {
        DatabaseKind.PostgreSql => "postgres",
        _ => string.Empty
    };

    /// <summary>类型的显示名。</summary>
    public static string DisplayName(DatabaseKind kind) => kind switch
    {
        DatabaseKind.SqlServer => "SQL Server",
        DatabaseKind.MySql => "MySQL",
        DatabaseKind.PostgreSql => "PostgreSQL",
        DatabaseKind.Sqlite => "SQLite",
        _ => kind.ToString()
    };

    /// <summary>未填写名称时，用类型与主机或文件生成显示名。</summary>
    public static string SuggestName(ConnectionProfile profile)
    {
        if (!string.IsNullOrWhiteSpace(profile.Name))
        {
            return profile.Name.Trim();
        }

        var kind = DisplayName(profile.Kind);
        if (profile.Kind == DatabaseKind.Sqlite)
        {
            var file = string.IsNullOrWhiteSpace(profile.FilePath)
                ? "未命名"
                : Path.GetFileNameWithoutExtension(profile.FilePath);
            return $"{kind} {file}";
        }

        var host = string.IsNullOrWhiteSpace(profile.Host) ? "localhost" : profile.Host.Trim();
        return $"{kind} {host}";
    }
}
