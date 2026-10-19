using VeeyaDB.Basis;

namespace VeeyaDB.Core;

/// <summary>
/// 一条保存的连接位。
/// </summary>
public sealed class ConnectionProfile
{
    /// <summary>主键。</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>显示名称。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>数据库种类。</summary>
    public DatabaseKind Kind { get; set; }

    /// <summary>主机。SQLite 不使用。</summary>
    public string Host { get; set; } = "localhost";

    /// <summary>端口。0 表示使用该库默认端口。</summary>
    public int Port { get; set; }

    /// <summary>默认数据库。</summary>
    public string DatabaseName { get; set; } = string.Empty;

    /// <summary>SQLite 文件路径。</summary>
    public string FilePath { get; set; } = string.Empty;

    /// <summary>账号。</summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>明文密码，只存在于内存。</summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>SQL Server 是否使用 Windows 集成认证。</summary>
    public bool IntegratedSecurity { get; set; }

    /// <summary>只读连接。</summary>
    public bool IsReadOnly { get; set; }

    /// <summary>分组。</summary>
    public string GroupName { get; set; } = string.Empty;

    /// <summary>上次使用的数据库。</summary>
    public string LastDatabase { get; set; } = string.Empty;

    /// <summary>动态连接位编号，从 100 开始。0 表示尚未分配。</summary>
    public int Slot { get; set; }
}
