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
    private readonly ICatalog _catalog;
    private CancellationTokenSource? _current;

    private UserSession(ConnectionProfile profile, DBInstance database)
    {
        Profile = profile;
        _database = database;
        _catalog = Catalogs.For(profile.Kind);
    }

    /// <summary>打开这个会话时使用的连接位。</summary>
    public ConnectionProfile Profile { get; }

    /// <summary>按连接位创建会话。</summary>
    public static UserSession Open(ConnectionProfile profile)
    {
        var config = new DataBase
        {
            name = profile.Name,
            dbType = ToMooType(profile.Kind),
            DBConnectStr = BuildConnectionString(profile),
            databaseName = string.IsNullOrWhiteSpace(profile.LastDatabase) ? profile.DatabaseName : profile.LastDatabase,
            writable = !profile.IsReadOnly
        };
        var cash = new DBInsCash
        {
            dialectFactory = new DialectFactory()
        };
        return new UserSession(profile, cash.buildInstance(config));
    }

    /// <summary>读取指定库的表。schema 为空时使用会话当前库。</summary>
    public async Task<IReadOnlyList<TableNode>> ListTablesAsync(string? schema, CancellationToken cancellationToken)
    {
        var rows = await QueryAsync(_catalog.TablesSql(schema), cancellationToken);
        return rows.Select(row => _catalog.ReadTable(row)).ToList();
    }

    /// <summary>读取服务器上的数据库名。当前只用于未指定库的 MySQL 连接。</summary>
    public async Task<IReadOnlyList<string>> ListDatabasesAsync(CancellationToken cancellationToken)
    {
        var rows = await QueryAsync(MySqlCatalog.DatabaseListSql, cancellationToken);
        return rows
            .Select(row => Convert.ToString(row[0]) ?? string.Empty)
            .Where(name => name.Length > 0)
            .ToList();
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
            var rows = new List<IReadOnlyList<object?>>();
            var columns = new List<ResultColumn>();
            var runner = new DBExecutor(_database);
            try
            {
                await runner.ExecuteCmdAsync(cmd, async (executor, context) =>
                {
                    var reader = await executor.ExecuteReaderAsync(context, _current.Token);
                    try
                    {
                        for (var i = 0; i < reader.FieldCount; i++)
                        {
                            columns.Add(new ResultColumn { Name = reader.GetName(i) });
                        }

                        while (await reader.ReadAsync(_current.Token))
                        {
                            var row = new object[reader.FieldCount];
                            reader.GetValues(row);
                            rows.Add(row);
                        }
                    }
                    finally
                    {
                        await reader.DisposeAsync();
                    }

                    return 0;
                });
            }
            finally
            {
                runner.Dispose();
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

        var affected = 0;
        var writeRunner = new DBExecutor(_database);
        try
        {
            affected = await writeRunner.ExecuteCmdAsync(cmd, (executor, context) =>
                executor.ExecuteNonQueryAsync(context, _current.Token));
        }
        finally
        {
            writeRunner.Dispose();
        }
        watch.Stop();
        return new ResultTable
        {
            AffectedRows = affected,
            Elapsed = watch.Elapsed,
            Rewritten = rewritten
        };
    }

    private async Task<List<object[]>> QueryAsync(string sql, CancellationToken cancellationToken)
    {
        var runner = new DBExecutor(_database);
        try
        {
            return await runner.ExecuteCmdAsync(new SQLCmd(sql), async (executor, context) =>
            {
                var reader = await executor.ExecuteReaderAsync(context, cancellationToken);
                try
                {
                    var rows = new List<object[]>();
                    while (await reader.ReadAsync(cancellationToken))
                    {
                        var row = new object[reader.FieldCount];
                        reader.GetValues(row);
                        rows.Add(row);
                    }

                    return rows;
                }
                finally
                {
                    await reader.DisposeAsync();
                }
            });
        }
        finally
        {
            runner.Dispose();
        }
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
