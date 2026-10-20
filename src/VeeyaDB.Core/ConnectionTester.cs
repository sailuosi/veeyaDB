using mooSQL.data;
using VeeyaDB.Basis;

namespace VeeyaDB.Core;

/// <summary>
/// 短生命周期试连。不写入对象树，不占用用户会话连接位。
/// </summary>
public static class ConnectionTester
{
    /// <summary>试连专用连接位，远离用户动态位。</summary>
    private const int TestSlot = 2_000_000;

    /// <summary>试连连接超时（秒）。主机不可达时尽快失败，避免长时间卡住。</summary>
    private const int ConnectTimeoutSeconds = 5;

    /// <summary>对给定配置执行一次轻量查询以验证连通。</summary>
    public static Task<ConnectionTestResult> TryAsync(ConnectionProfile profile, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(profile);

        if (profile.Kind == DatabaseKind.Sqlite)
        {
            if (string.IsNullOrWhiteSpace(profile.FilePath))
            {
                return Task.FromResult(ConnectionTestResult.Fail("请填写 SQLite 文件路径。"));
            }
        }
        else if (string.IsNullOrWhiteSpace(profile.Host))
        {
            return Task.FromResult(ConnectionTestResult.Fail("请填写主机。"));
        }

        // mooSQL 的 exeQueryAsync 会在调用线程同步 Open 连接；
        // 主机不可达时 TCP 超时会冻住 UI，因此整段放到线程池执行。
        return Task.Run(() => TryCore(profile, cancellationToken), cancellationToken);
    }

    private static ConnectionTestResult TryCore(ConnectionProfile profile, CancellationToken cancellationToken)
    {
        var config = new DataBase
        {
            name = string.IsNullOrWhiteSpace(profile.Name) ? "test" : profile.Name,
            dbType = UserSession.ToDataBaseType(profile.Kind),
            DBConnectStr = WithConnectTimeout(UserSession.BuildConnectionString(profile), profile.Kind),
            databaseName = string.IsNullOrWhiteSpace(profile.LastDatabase) ? profile.DatabaseName : profile.LastDatabase,
            writable = !profile.IsReadOnly
        };

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            DBCash.Mount(TestSlot, config);
            var database = DBCash.Get(TestSlot);
            // 同步查询即可：已在后台线程，且避免假异步路径里同步 Open 的歧义。
            var cmd = new SQLCmd("SELECT 1") { timeout = ConnectTimeoutSeconds };
            _ = database.useSQL().exeQuery(cmd);
            cancellationToken.ThrowIfCancellationRequested();
            return ConnectionTestResult.Ok("连接成功。");
        }
        catch (OperationCanceledException)
        {
            return ConnectionTestResult.Fail("测试已取消。");
        }
        catch (Exception ex)
        {
            return ConnectionTestResult.Fail(Describe(ex));
        }
    }

    private static string WithConnectTimeout(string connectionString, DatabaseKind kind)
    {
        if (string.IsNullOrWhiteSpace(connectionString) || kind == DatabaseKind.Sqlite)
        {
            return connectionString;
        }

        return kind switch
        {
            DatabaseKind.SqlServer => Append(connectionString, $"Connect Timeout={ConnectTimeoutSeconds}"),
            DatabaseKind.MySql => Append(connectionString, $"Connection Timeout={ConnectTimeoutSeconds}"),
            DatabaseKind.PostgreSql => Append(connectionString, $"Timeout={ConnectTimeoutSeconds}"),
            _ => connectionString
        };
    }

    private static string Append(string connectionString, string pair) =>
        connectionString.TrimEnd(';') + ";" + pair;

    private static string Describe(Exception ex)
    {
        var text = ex.GetBaseException().Message?.Trim() ?? ex.Message?.Trim() ?? "未知错误。";
        var lower = text.ToLowerInvariant();
        if (lower.Contains("password") || lower.Contains("login") || lower.Contains("authentication")
            || lower.Contains("access denied") || lower.Contains("认证") || lower.Contains("密码"))
        {
            return "认证失败。" + Environment.NewLine + text;
        }

        if (lower.Contains("timeout") || lower.Contains("timed out") || lower.Contains("超时"))
        {
            return "连接超时，请检查主机、端口与网络。" + Environment.NewLine + text;
        }

        if (lower.Contains("network") || lower.Contains("refused")
            || lower.Contains("could not connect") || lower.Contains("无法连接") || lower.Contains("主机"))
        {
            return "网络不通或主机不可达。" + Environment.NewLine + text;
        }

        if (lower.Contains("does not exist") || lower.Contains("unknown database")
            || lower.Contains("cannot open") || lower.Contains("找不到") || lower.Contains("不存在"))
        {
            return "库或文件不存在。" + Environment.NewLine + text;
        }

        return text;
    }
}

/// <summary>测试连接的结果。</summary>
public sealed class ConnectionTestResult
{
    /// <summary>是否成功。</summary>
    public bool Succeeded { get; init; }

    /// <summary>给用户看的说明。</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>成功结果。</summary>
    public static ConnectionTestResult Ok(string message) => new() { Succeeded = true, Message = message };

    /// <summary>失败结果。</summary>
    public static ConnectionTestResult Fail(string message) => new() { Succeeded = false, Message = message };
}
