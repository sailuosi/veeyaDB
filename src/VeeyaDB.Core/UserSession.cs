using System.Data;
using System.Diagnostics;
using mooSQL.data;
using VeeyaDB.Basis;

namespace VeeyaDB.Core;

/// <summary>
/// 一个用户数据库会话。负责执行脚本和读取表清单。
/// </summary>
public sealed class UserSession : IDisposable
{
    private readonly DBInstance _database;
    private CancellationTokenSource? _current;

    private UserSession(ConnectionProfile profile, DBInstance database)
    {
        Profile = profile;
        _database = database;
    }

    /// <summary>打开这个会话时使用的连接位。</summary>
    public ConnectionProfile Profile { get; }

    /// <summary>按已分配的连接位登记并打开会话。</summary>
    public static UserSession Open(ConnectionProfile profile)
    {
        if (profile.Slot < DBCash.DynamicStart)
        {
            throw new VeeyaException("连接", "这条连接还没有分配连接位。");
        }

        var config = new DataBase
        {
            name = profile.Name,
            dbType = ToMooType(profile.Kind),
            DBConnectStr = BuildConnectionString(profile),
            databaseName = string.IsNullOrWhiteSpace(profile.LastDatabase) ? profile.DatabaseName : profile.LastDatabase,
            writable = !profile.IsReadOnly
        };
        DBCash.Mount(profile.Slot, config);
        return new UserSession(profile, DBCash.Get(profile.Slot));
    }

    /// <summary>读取指定库的表。schema 为空时使用会话当前库。</summary>
    public async Task<IReadOnlyList<TableNode>> ListTablesAsync(string? schema, CancellationToken cancellationToken)
    {
        var sql = _database.dialect.sentence.GetTableInfoListSql;
        if (!string.IsNullOrWhiteSpace(schema))
        {
            var literal = "'" + schema.Replace("'", "''", StringComparison.Ordinal) + "'";
            sql = sql.Replace("(select database())", literal, StringComparison.OrdinalIgnoreCase);
        }

        var tables = await _database.useSQL().exeQueryAsync<DbTableInfo>(new SQLCmd(sql));
        cancellationToken.ThrowIfCancellationRequested();
        return tables
            .Where(table => !string.IsNullOrWhiteSpace(table.Name))
            .Select(table => new TableNode
            {
                Name = table.Name,
                Schema = table.Schema ?? string.Empty,
                Comment = table.Comment ?? string.Empty
            })
            .ToList();
    }

    /// <summary>读取服务器上的数据库名。</summary>
    public async Task<IReadOnlyList<string>> ListDatabasesAsync(CancellationToken cancellationToken)
    {
        if (Profile.Kind == DatabaseKind.Sqlite)
        {
            return [];
        }

        var table = await _database.useSQL().exeQueryAsync(new SQLCmd(_database.dialect.sentence.GetDataBaseSql));
        cancellationToken.ThrowIfCancellationRequested();
        var names = new List<string>();
        foreach (DataRow row in table.Rows)
        {
            var name = Convert.ToString(row[0]) ?? string.Empty;
            if (name.Length > 0)
            {
                names.Add(name);
            }
        }

        return names;
    }

    /// <summary>
    /// 执行一条脚本。语句先切分，再经过只读和无条件写入闸门。
    /// </summary>
    public async Task<IReadOnlyList<ResultTable>> ExecuteAsync(
        string script,
        AppSettings settings,
        bool confirmAll,
        CancellationToken cancellationToken)
    {
        var statements = StatementSplitter.Split(script);
        var results = new List<ResultTable>();
        foreach (var statement in statements)
        {
            var decision = SqlGate.Evaluate(statement.Text, Profile.IsReadOnly, settings.AllowUnconditionalWrite);
            if (decision == GateDecision.RejectReadOnly)
            {
                throw new VeeyaException("执行", "只读连接不能执行这条语句。");
            }

            if (decision == GateDecision.RejectUnconditionalWrite)
            {
                throw new VeeyaException("执行", "已拒绝没有条件的 UPDATE 或 DELETE。");
            }

            if (settings.FetchMode == ResultFetchMode.All && !confirmAll)
            {
                FetchSql.Apply(statement.Text, Profile.Kind, ResultFetchMode.Page, 1, 1, 1, out var canLimit);
                if (canLimit)
                {
                    throw new VeeyaException("执行", "取数方式为全部，执行前需要确认。");
                }
            }

            var sql = FetchSql.Apply(statement.Text, Profile.Kind, settings.FetchMode, page: 1, settings.PageSize, settings.TopN, out var rewritten);
            results.Add(await RunOneAsync(sql, settings.CommandTimeoutSeconds, rewritten, cancellationToken));
        }

        return results;
    }

    /// <summary>取消当前正在执行的命令。</summary>
    public void Cancel() => _current?.Cancel();

    /// <inheritdoc />
    public void Dispose()
    {
        _current?.Cancel();
        _current?.Dispose();
    }

    private async Task<ResultTable> RunOneAsync(string sql, int timeoutSeconds, bool rewritten, CancellationToken cancellationToken)
    {
        _current?.Dispose();
        _current = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var watch = Stopwatch.StartNew();
        var cmd = new SQLCmd(sql) { timeout = timeoutSeconds };
        if (LooksLikeQuery(sql))
        {
            var table = await _database.useSQL().exeQueryAsync(cmd);
            _current.Token.ThrowIfCancellationRequested();
            var columns = table.Columns.Cast<DataColumn>().Select(column => new ResultColumn { Name = column.ColumnName }).ToList();
            var rows = new List<IReadOnlyList<object?>>();
            foreach (DataRow row in table.Rows)
            {
                var values = new object?[table.Columns.Count];
                for (var i = 0; i < values.Length; i++)
                {
                    values[i] = row.IsNull(i) ? null : row[i];
                }

                rows.Add(values);
            }

            watch.Stop();
            return new ResultTable
            {
                Columns = columns,
                Rows = rows,
                AffectedRows = rows.Count,
                Elapsed = watch.Elapsed,
                Rewritten = rewritten
            };
        }

        var affected = await _database.useSQL().exeNonQueryAsync(cmd);
        _current.Token.ThrowIfCancellationRequested();
        watch.Stop();
        return new ResultTable
        {
            AffectedRows = affected,
            Elapsed = watch.Elapsed,
            Rewritten = rewritten
        };
    }

    private static bool LooksLikeQuery(string sql)
    {
        var trimmed = sql.TrimStart();
        return trimmed.StartsWith("SELECT", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("WITH", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("EXPLAIN", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("SHOW", StringComparison.OrdinalIgnoreCase);
    }

    private static DataBaseType ToMooType(DatabaseKind kind) => kind switch
    {
        DatabaseKind.SqlServer => DataBaseType.MSSQL,
        DatabaseKind.MySql => DataBaseType.MySQL,
        DatabaseKind.PostgreSql => DataBaseType.PostgreSQL,
        DatabaseKind.Sqlite => DataBaseType.SQLite,
        _ => throw new VeeyaException("连接", "不支持的数据库种类。")
    };

    private static string BuildConnectionString(ConnectionProfile profile)
    {
        var database = string.IsNullOrWhiteSpace(profile.LastDatabase) ? profile.DatabaseName : profile.LastDatabase;
        var port = profile.Port;
        return profile.Kind switch
        {
            DatabaseKind.SqlServer => profile.IntegratedSecurity
                ? $"Server={profile.Host}{(port > 0 ? "," + port : "")};Database={database};Integrated Security=True;TrustServerCertificate=True"
                : $"Server={profile.Host}{(port > 0 ? "," + port : "")};Database={database};User Id={profile.UserName};Password={profile.Password};TrustServerCertificate=True",
            DatabaseKind.MySql => $"Server={profile.Host};Port={(port > 0 ? port : 3306)};Database={database};User ID={profile.UserName};Password={profile.Password}",
            DatabaseKind.PostgreSql => $"Host={profile.Host};Port={(port > 0 ? port : 5432)};Database={database};Username={profile.UserName};Password={profile.Password}",
            DatabaseKind.Sqlite => $"Data Source={profile.FilePath}",
            _ => throw new VeeyaException("连接", "不支持的数据库种类。")
        };
    }
}
