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
    private DBInstance _database;
    private string _activeDatabase;
    private CancellationTokenSource? _current;

    private UserSession(ConnectionProfile profile, DBInstance database, string activeDatabase)
    {
        Profile = profile;
        _database = database;
        _activeDatabase = activeDatabase;
    }

    /// <summary>打开这个会话时使用的连接位。</summary>
    public ConnectionProfile Profile { get; }

    /// <summary>当前会话实际连上的数据库名。</summary>
    public string ActiveDatabase => _activeDatabase;

    /// <summary>按已分配的连接位登记并打开会话。</summary>
    public static UserSession Open(ConnectionProfile profile)
    {
        if (profile.Slot < DBCash.DynamicStart)
        {
            throw new VeeyaException("连接", "这条连接还没有分配连接位。");
        }

        var database = string.IsNullOrWhiteSpace(profile.LastDatabase) ? profile.DatabaseName : profile.LastDatabase;
        var config = new DataBase
        {
            name = profile.Name,
            dbType = ToMooType(profile.Kind),
            DBConnectStr = BuildConnectionString(profile, database),
            databaseName = database,
            writable = !profile.IsReadOnly
        };
        DBCash.Mount(profile.Slot, config);
        return new UserSession(profile, DBCash.Get(profile.Slot), database ?? string.Empty);
    }

    /// <summary>
    /// 切换到指定数据库（PostgreSQL / SQL Server 浏览其他库时需要重连）。
    /// MySQL 通常不必切换，目录 SQL 可带库名。
    /// </summary>
    public void UseDatabase(string database)
    {
        if (string.IsNullOrWhiteSpace(database))
        {
            return;
        }

        if (string.Equals(_activeDatabase, database, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var config = new DataBase
        {
            name = Profile.Name,
            dbType = ToMooType(Profile.Kind),
            DBConnectStr = BuildConnectionString(Profile, database),
            databaseName = database,
            writable = !Profile.IsReadOnly
        };
        DBCash.Mount(Profile.Slot, config);
        _database = DBCash.Get(Profile.Slot);
        _activeDatabase = database;
    }

    /// <summary>读取当前库下的模式名（PostgreSQL / SQL Server）。</summary>
    public Task<IReadOnlyList<string>> ListSchemasAsync(CancellationToken cancellationToken) =>
        Task.Run(() =>
        {
            var sql = Profile.Kind switch
            {
                DatabaseKind.PostgreSql =>
                    "SELECT nspname AS Name FROM pg_namespace " +
                    "WHERE nspname NOT LIKE 'pg_%' AND nspname <> 'information_schema' " +
                    "ORDER BY nspname",
                DatabaseKind.SqlServer =>
                    "SELECT name AS Name FROM sys.schemas " +
                    "WHERE name NOT IN ('guest','INFORMATION_SCHEMA','sys') " +
                    "AND name NOT LIKE 'db_%' ORDER BY name",
                _ => null
            };
            if (sql is null)
            {
                return (IReadOnlyList<string>)[];
            }

            var table = _database.useSQL().exeQuery(new SQLCmd(sql));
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

            return (IReadOnlyList<string>)names;
        }, cancellationToken);

    /// <summary>
    /// 读取表清单。
    /// <paramref name="catalog"/>：MySQL 下的数据库名；其它库可空。
    /// <paramref name="schema"/>：PostgreSQL / SQL Server 的模式名（如 public、dbo）。
    /// </summary>
    public Task<IReadOnlyList<TableNode>> ListTablesAsync(string? catalog, string? schema, CancellationToken cancellationToken) =>
        Task.Run(() =>
        {
            var sql = ResolveTableListSql(catalog, schema);
            var tables = _database.useSQL().exeQuery<DbTableInfo>(new SQLCmd(sql));
            cancellationToken.ThrowIfCancellationRequested();
            return (IReadOnlyList<TableNode>)tables
                .Where(table => !string.IsNullOrWhiteSpace(table.Name))
                .Select(table => new TableNode
                {
                    Name = table.Name,
                    Schema = string.IsNullOrWhiteSpace(table.Schema) ? schema ?? string.Empty : table.Schema,
                    Comment = table.Comment ?? string.Empty
                })
                .ToList();
        }, cancellationToken);

    /// <summary>读取视图清单。参数含义同 <see cref="ListTablesAsync"/>。</summary>
    public Task<IReadOnlyList<CatalogObject>> ListViewsAsync(string? catalog, string? schema, CancellationToken cancellationToken) =>
        Task.Run(() =>
        {
            var sql = ResolveViewListSql(catalog, schema);
            if (string.IsNullOrWhiteSpace(sql))
            {
                return (IReadOnlyList<CatalogObject>)[];
            }

            var table = _database.useSQL().exeQuery(new SQLCmd(sql));
            cancellationToken.ThrowIfCancellationRequested();
            var views = new List<CatalogObject>();
            foreach (DataRow row in table.Rows)
            {
                var name = ReadCell(row, "Name", "name", "TABLE_NAME", "view_name");
                if (string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                views.Add(new CatalogObject
                {
                    Name = name,
                    Schema = schema ?? ReadCell(row, "Schema", "schema") ?? string.Empty,
                    Comment = ReadCell(row, "Comment", "Description", "description") ?? string.Empty,
                    Kind = CatalogObjectKind.View
                });
            }

            return (IReadOnlyList<CatalogObject>)views;
        }, cancellationToken);

    /// <summary>
    /// 读取指定表或视图的列。
    /// <paramref name="catalog"/>：MySQL 数据库名；其它库可空。
    /// <paramref name="schema"/>：PostgreSQL / SQL Server 模式名。
    /// </summary>
    public async Task<IReadOnlyList<ColumnNode>> ListColumnsAsync(
        string? catalog,
        string? schema,
        string tableName,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(tableName))
        {
            return [];
        }

        if (Profile.Kind == DatabaseKind.Sqlite)
        {
            return await ListSqliteColumnsAsync(tableName, cancellationToken);
        }

        if (Profile.Kind == DatabaseKind.SqlServer)
        {
            return await Task.Run(() =>
            {
                var columns = _database.dialect.sentence.GetDbColumnsByTableName(tableName);
                cancellationToken.ThrowIfCancellationRequested();
                return columns
                    .Where(column => !string.IsNullOrWhiteSpace(column.Name))
                    .Select(column => new ColumnNode
                    {
                        Name = column.Name,
                        Comment = column.Comment ?? string.Empty,
                        DataType = column.DbTypeText ?? string.Empty
                    })
                    .ToList();
            }, cancellationToken);
        }

        var template = _database.dialect.sentence.GetColumnInfosByTableNameSql;
        if (string.IsNullOrWhiteSpace(template))
        {
            return [];
        }

        var escaped = tableName.Replace("'", "''", StringComparison.Ordinal);
        var sql = ApplyCatalogAndSchema(
            string.Format(System.Globalization.CultureInfo.InvariantCulture, template, escaped),
            catalog,
            schema);
        var table = await _database.useSQL().exeQueryAsync(new SQLCmd(sql));
        cancellationToken.ThrowIfCancellationRequested();
        return MapColumns(table);
    }

    /// <summary>读取服务器上的数据库名。</summary>
    public Task<IReadOnlyList<string>> ListDatabasesAsync(CancellationToken cancellationToken)
    {
        if (Profile.Kind == DatabaseKind.Sqlite)
        {
            return Task.FromResult<IReadOnlyList<string>>([]);
        }

        return Task.Run(() =>
        {
            var table = _database.useSQL().exeQuery(new SQLCmd(_database.dialect.sentence.GetDataBaseSql));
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

            return (IReadOnlyList<string>)names;
        }, cancellationToken);
    }

    /// <summary>
    /// 加载表设计快照（列结构、表注释）。用于设计页草稿。
    /// </summary>
    public Task<TableDesignModel> LoadTableDesignAsync(
        string? catalog,
        string? schema,
        string tableName,
        string? tableComment,
        CancellationToken cancellationToken) =>
        Task.Run(() =>
        {
            if (string.IsNullOrWhiteSpace(tableName))
            {
                throw new VeeyaException("DDL", "表名不能为空。");
            }

            if (!string.IsNullOrWhiteSpace(catalog)
                && Profile.Kind is DatabaseKind.PostgreSql or DatabaseKind.SqlServer)
            {
                UseDatabase(catalog);
            }

            var comment = tableComment;
            if (string.IsNullOrWhiteSpace(comment))
            {
                try
                {
                    comment = _database.dialect.sentence.GetDbTableCaptionByName(tableName) ?? string.Empty;
                }
                catch
                {
                    comment = string.Empty;
                }
            }

            var columns = LoadDesignColumns(catalog, schema, tableName);
            cancellationToken.ThrowIfCancellationRequested();

            var model = new TableDesignModel
            {
                OriginalName = tableName,
                Name = tableName,
                Schema = schema ?? string.Empty,
                Catalog = catalog ?? string.Empty,
                Comment = comment ?? string.Empty,
                OriginalComment = comment ?? string.Empty,
                Kind = Profile.Kind,
                IsReadOnly = Profile.IsReadOnly
            };
            foreach (var column in columns)
            {
                model.Columns.Add(column);
            }

            return model;
        }, cancellationToken);

    /// <summary>比较草稿与快照，生成 DDL 批次。</summary>
    public ScriptBatch DiffTableDesign(TableDesignModel baseline, TableDesignModel draft) =>
        TableDesignDiffer.Diff(baseline, draft, _database);

    /// <summary>
    /// 执行 DDL 批次。只读连接直接拒绝。任一条失败则停止，不回滚已执行语句。
    /// </summary>
    public async Task<DdlBatchResult> ExecuteDdlBatchAsync(ScriptBatch batch, CancellationToken cancellationToken)
    {
        if (Profile.IsReadOnly)
        {
            return new DdlBatchResult
            {
                ErrorMessage = "只读连接不能执行表结构变更。"
            };
        }

        if (batch.IsEmpty)
        {
            return new DdlBatchResult();
        }

        var executed = 0;
        foreach (var statement in batch.Statements)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                _current?.Dispose();
                _current = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                await _database.useSQL().exeNonQueryAsync(new SQLCmd(statement.Sql));
                _current.Token.ThrowIfCancellationRequested();
                executed++;
            }
            catch (Exception ex)
            {
                return new DdlBatchResult
                {
                    ExecutedCount = executed,
                    FailedSql = statement.Sql,
                    ErrorMessage = ex.GetBaseException().Message
                };
            }
        }

        return new DdlBatchResult { ExecutedCount = executed };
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

    private List<ColumnDesignModel> LoadDesignColumns(string? catalog, string? schema, string tableName)
    {
        if (Profile.Kind == DatabaseKind.Sqlite)
        {
            return LoadSqliteDesignColumns(tableName);
        }

        try
        {
            var dbColumns = _database.dialect.sentence.GetDbColumnsByTableName(tableName);
            if (dbColumns.Count > 0)
            {
                return dbColumns
                    .Where(c => !string.IsNullOrWhiteSpace(c.Name))
                    .Select(MapDesignColumn)
                    .ToList();
            }
        }
        catch
        {
            // 回退到目录 SQL。
        }

        var template = _database.dialect.sentence.GetColumnInfosByTableNameSql;
        if (string.IsNullOrWhiteSpace(template))
        {
            return [];
        }

        var escaped = tableName.Replace("'", "''", StringComparison.Ordinal);
        var sql = ApplyCatalogAndSchema(
            string.Format(System.Globalization.CultureInfo.InvariantCulture, template, escaped),
            catalog,
            schema);
        var table = _database.useSQL().exeQuery(new SQLCmd(sql));
        return MapDesignColumnsFromTable(table);
    }

    private List<ColumnDesignModel> LoadSqliteDesignColumns(string tableName)
    {
        var escaped = tableName.Replace("'", "''", StringComparison.Ordinal);
        var table = _database.useSQL().exeQuery(new SQLCmd($"PRAGMA table_info('{escaped}')"));
        var columns = new List<ColumnDesignModel>();
        var position = 0;
        foreach (DataRow row in table.Rows)
        {
            var name = ReadCell(row, "name", "Name");
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            var type = ReadCell(row, "type", "Type") ?? "TEXT";
            var notNull = Convert.ToInt32(row.Table.Columns.Contains("notnull") ? row["notnull"] : 0) != 0;
            var pk = Convert.ToInt32(row.Table.Columns.Contains("pk") ? row["pk"] : 0) != 0;
            var defaultValue = ReadCell(row, "dflt_value") ?? string.Empty;
            var column = new ColumnDesignModel
            {
                OriginalName = name,
                Name = name,
                DataType = type,
                DataTypeFull = type,
                IsNullable = !notNull,
                IsPrimary = pk,
                DefaultValue = defaultValue,
                Position = position++
            };
            column.NormalizeTypeParts();
            columns.Add(column);
        }

        return columns;
    }

    private static ColumnDesignModel MapDesignColumn(DbColumnInfo column)
    {
        var model = new ColumnDesignModel
        {
            OriginalName = column.Name,
            Name = column.Name,
            DataType = column.DbTypeText ?? string.Empty,
            DataTypeFull = string.IsNullOrWhiteSpace(column.DbTypeTextFull) ? column.DbTypeText ?? string.Empty : column.DbTypeTextFull,
            MaxLength = column.MaxLength,
            Precision = column.Precision,
            Scale = column.Scale,
            IsNullable = column.IsNullable,
            IsPrimary = column.IsPrimary,
            IsIdentity = column.IsIdentity,
            DefaultValue = column.DefaultValue ?? string.Empty,
            Comment = column.Comment ?? string.Empty,
            Position = column.Position
        };
        model.NormalizeTypeParts();
        return model;
    }

    private static List<ColumnDesignModel> MapDesignColumnsFromTable(DataTable table)
    {
        var columns = new List<ColumnDesignModel>();
        var position = 0;
        foreach (DataRow row in table.Rows)
        {
            var name = ReadCell(row, "Name", "ColumnName", "name", "column_name");
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            var type = ReadCell(row, "DbTypeText", "DataType", "type") ?? string.Empty;
            var full = ReadCell(row, "DbTypeTextFull", "FullType") ?? type;
            var column = new ColumnDesignModel
            {
                OriginalName = name,
                Name = name,
                DataType = type,
                DataTypeFull = full,
                MaxLength = ReadInt(row, "MaxLength", "ColumnLength", "character_maximum_length", "Length"),
                Precision = ReadInt(row, "Precision", "numeric_precision", "NumericPrecision"),
                Scale = ReadInt(row, "Scale", "numeric_scale", "DecimalDigits", "DecimalScale"),
                IsNullable = ReadBool(row, true, "IsNullable", "is_nullable", "Nullable"),
                IsPrimary = ReadBool(row, false, "IsPrimary", "is_primary", "PrimaryKey"),
                IsIdentity = ReadBool(row, false, "IsIdentity", "is_identity"),
                DefaultValue = ReadCell(row, "DefaultValue", "column_default", "Default") ?? string.Empty,
                Comment = ReadCell(row, "Comment", "ColumnDescription", "Caption") ?? string.Empty,
                Position = position++
            };
            column.NormalizeTypeParts();
            columns.Add(column);
        }

        return columns;
    }

    private static int ReadInt(DataRow row, params string[] names)
    {
        foreach (var name in names)
        {
            if (!row.Table.Columns.Contains(name) || row.IsNull(name))
            {
                continue;
            }

            var value = row[name];
            if (value is int i)
            {
                return i;
            }

            if (value is long l)
            {
                return l > int.MaxValue ? int.MaxValue : (int)l;
            }

            if (value is short s)
            {
                return s;
            }

            if (value is decimal d)
            {
                return (int)d;
            }

            if (int.TryParse(Convert.ToString(value), out var parsed))
            {
                return parsed;
            }
        }

        return 0;
    }

    private static bool ReadBool(DataRow row, bool defaultValue, params string[] names)
    {
        foreach (var name in names)
        {
            if (!row.Table.Columns.Contains(name) || row.IsNull(name))
            {
                continue;
            }

            var value = row[name];
            if (value is bool b)
            {
                return b;
            }

            var text = Convert.ToString(value);
            if (string.Equals(text, "YES", StringComparison.OrdinalIgnoreCase)
                || string.Equals(text, "true", StringComparison.OrdinalIgnoreCase)
                || text == "1")
            {
                return true;
            }

            if (string.Equals(text, "NO", StringComparison.OrdinalIgnoreCase)
                || string.Equals(text, "false", StringComparison.OrdinalIgnoreCase)
                || text == "0")
            {
                return false;
            }
        }

        return defaultValue;
    }

    private async Task<IReadOnlyList<ColumnNode>> ListSqliteColumnsAsync(string tableName, CancellationToken cancellationToken)
    {
        var escaped = tableName.Replace("'", "''", StringComparison.Ordinal);
        var table = await _database.useSQL().exeQueryAsync(new SQLCmd($"PRAGMA table_info('{escaped}')"));
        cancellationToken.ThrowIfCancellationRequested();
        var columns = new List<ColumnNode>();
        foreach (DataRow row in table.Rows)
        {
            var name = ReadCell(row, "name", "Name");
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            columns.Add(new ColumnNode
            {
                Name = name,
                DataType = ReadCell(row, "type", "Type") ?? string.Empty
            });
        }

        return columns;
    }

    private static IReadOnlyList<ColumnNode> MapColumns(DataTable table)
    {
        var columns = new List<ColumnNode>();
        foreach (DataRow row in table.Rows)
        {
            var name = ReadCell(row, "Name", "ColumnName", "name", "column_name");
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            columns.Add(new ColumnNode
            {
                Name = name,
                Comment = ReadCell(row, "Comment", "ColumnDescription", "Caption") ?? string.Empty,
                DataType = ReadCell(row, "DbTypeText", "DataType", "type") ?? string.Empty
            });
        }

        return columns;
    }

    private string ResolveTableListSql(string? catalog, string? schema)
    {
        if (Profile.Kind == DatabaseKind.SqlServer && !string.IsNullOrWhiteSpace(schema))
        {
            var lit = schema.Replace("'", "''", StringComparison.Ordinal);
            return
                "SELECT t.name AS Name, Convert(varchar(max), ep.value) as Comment " +
                "FROM sys.tables t " +
                "INNER JOIN sys.schemas s ON t.schema_id = s.schema_id " +
                "LEFT JOIN sys.extended_properties ep ON ep.major_id = t.object_id AND ep.minor_id = 0 AND ep.name = 'MS_Description' " +
                $"WHERE s.name = '{lit}' ORDER BY t.name";
        }

        return ApplyCatalogAndSchema(_database.dialect.sentence.GetTableInfoListSql, catalog, schema);
    }

    private string? ResolveViewListSql(string? catalog, string? schema)
    {
        if (Profile.Kind == DatabaseKind.SqlServer && !string.IsNullOrWhiteSpace(schema))
        {
            var lit = schema.Replace("'", "''", StringComparison.Ordinal);
            return
                "SELECT v.name AS Name, Convert(varchar(max), ep.value) as Comment " +
                "FROM sys.views v " +
                "INNER JOIN sys.schemas s ON v.schema_id = s.schema_id " +
                "LEFT JOIN sys.extended_properties ep ON ep.major_id = v.object_id AND ep.minor_id = 0 AND ep.name = 'MS_Description' " +
                $"WHERE s.name = '{lit}' ORDER BY v.name";
        }

        var sql = _database.dialect.sentence.GetViewInfoListSql;
        if (string.IsNullOrWhiteSpace(sql))
        {
            return sql;
        }

        return ApplyCatalogAndSchema(sql, catalog, schema);
    }

    /// <summary>
    /// 把方言 SQL 里的当前库 / 当前模式占位换成显式名字。
    /// MySQL：替换 <c>(select database())</c>；PostgreSQL：替换 <c>current_schema()</c>。
    /// </summary>
    private static string ApplyCatalogAndSchema(string sql, string? catalog, string? schema)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            return sql;
        }

        if (!string.IsNullOrWhiteSpace(catalog))
        {
            var lit = "'" + catalog.Replace("'", "''", StringComparison.Ordinal) + "'";
            sql = sql.Replace("(select database())", lit, StringComparison.OrdinalIgnoreCase);
        }

        if (!string.IsNullOrWhiteSpace(schema))
        {
            var lit = "'" + schema.Replace("'", "''", StringComparison.Ordinal) + "'";
            sql = sql.Replace("current_schema()", lit, StringComparison.OrdinalIgnoreCase);
        }

        return sql;
    }

    private static string? ReadCell(DataRow row, params string[] names)
    {
        foreach (var name in names)
        {
            if (!row.Table.Columns.Contains(name))
            {
                continue;
            }

            if (row.IsNull(name))
            {
                return string.Empty;
            }

            var text = Convert.ToString(row[name]);
            if (!string.IsNullOrWhiteSpace(text))
            {
                return text;
            }
        }

        if (names.Length > 0 && row.Table.Columns.Count > 0)
        {
            // 部分视图 SQL 只按位置返回名称。
            if (names[0].Equals("Name", StringComparison.OrdinalIgnoreCase) || names[0].Equals("name", StringComparison.OrdinalIgnoreCase))
            {
                return Convert.ToString(row[0]);
            }
        }

        return null;
    }

    private static DataBaseType ToMooType(DatabaseKind kind) => kind switch
    {
        DatabaseKind.SqlServer => DataBaseType.MSSQL,
        DatabaseKind.MySql => DataBaseType.MySQL,
        DatabaseKind.PostgreSql => DataBaseType.PostgreSQL,
        DatabaseKind.Sqlite => DataBaseType.SQLite,
        _ => throw new VeeyaException("连接", "不支持的数据库种类。")
    };

    /// <summary>按连接位配置生成 mooSQL 连接串。</summary>
    public static string BuildConnectionString(ConnectionProfile profile) =>
        BuildConnectionString(profile, string.IsNullOrWhiteSpace(profile.LastDatabase) ? profile.DatabaseName : profile.LastDatabase);

    /// <summary>按指定数据库名生成连接串（用于切换库）。</summary>
    public static string BuildConnectionString(ConnectionProfile profile, string? database)
    {
        var port = ConnectionDefaults.ResolvePort(profile.Kind, profile.Port);
        return profile.Kind switch
        {
            DatabaseKind.SqlServer => profile.IntegratedSecurity
                ? $"Server={profile.Host}{(port > 0 ? "," + port : "")};Database={database};Integrated Security=True;TrustServerCertificate=True;Connect Timeout=15"
                : $"Server={profile.Host}{(port > 0 ? "," + port : "")};Database={database};User Id={profile.UserName};Password={profile.Password};TrustServerCertificate=True;Connect Timeout=15",
            DatabaseKind.MySql => $"Server={profile.Host};Port={port};Database={database};User ID={profile.UserName};Password={profile.Password};Connection Timeout=15",
            DatabaseKind.PostgreSql => $"Host={profile.Host};Port={port};Database={database};Username={profile.UserName};Password={profile.Password};Timeout=15",
            DatabaseKind.Sqlite => $"Data Source={profile.FilePath}",
            _ => throw new VeeyaException("连接", "不支持的数据库种类。")
        };
    }

    /// <summary>映射到 mooSQL 的库类型。</summary>
    public static DataBaseType ToDataBaseType(DatabaseKind kind) => ToMooType(kind);
}
