using Microsoft.Data.Sqlite;
using VeeyaDB.Basis;

namespace VeeyaDB.Core;

/// <summary>
/// 程序目录中的 SQLite 配置库。
/// </summary>
public sealed class AppStore : IDisposable
{
    private readonly SqliteConnection _connection;

    /// <summary>
    /// 打开或创建配置库。
    /// </summary>
    public AppStore(string databaseFile)
    {
        var directory = Path.GetDirectoryName(databaseFile);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        _connection = new SqliteConnection($"Data Source={databaseFile}");
        _connection.Open();
    }

    /// <summary>创建表。</summary>
    public void Initialize()
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS connection (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                db_kind TEXT NOT NULL,
                host TEXT,
                port INTEGER,
                database_name TEXT,
                file_path TEXT,
                user_name TEXT,
                password BLOB,
                integrated_security INTEGER NOT NULL,
                is_read_only INTEGER NOT NULL,
                group_name TEXT,
                last_database TEXT,
                sort_order INTEGER NOT NULL
            );
            CREATE TABLE IF NOT EXISTS query_document (
                id TEXT PRIMARY KEY,
                connection_id TEXT,
                sql_text TEXT NOT NULL,
                is_open INTEGER NOT NULL,
                sort_order INTEGER NOT NULL,
                updated_at TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS workspace (
                id INTEGER PRIMARY KEY CHECK (id = 1),
                active_connection_id TEXT,
                active_document_id TEXT
            );
            CREATE TABLE IF NOT EXISTS setting (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS query_history (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                connection_id TEXT,
                executed_at TEXT NOT NULL,
                elapsed_ms INTEGER,
                failed INTEGER NOT NULL,
                sql_text TEXT NOT NULL
            );
            """;
        cmd.ExecuteNonQuery();
    }

    /// <summary>读取全部连接位。</summary>
    public IReadOnlyList<ConnectionProfile> ListConnections()
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "SELECT id, name, db_kind, host, port, database_name, file_path, user_name, password, integrated_security, is_read_only, group_name, last_database FROM connection ORDER BY sort_order, name";
        using var reader = cmd.ExecuteReader();
        var list = new List<ConnectionProfile>();
        while (reader.Read())
        {
            list.Add(new ConnectionProfile
            {
                Id = reader.GetString(0),
                Name = reader.GetString(1),
                Kind = Enum.Parse<DatabaseKind>(reader.GetString(2)),
                Host = reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                Port = reader.IsDBNull(4) ? 0 : reader.GetInt32(4),
                DatabaseName = reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
                FilePath = reader.IsDBNull(6) ? string.Empty : reader.GetString(6),
                UserName = reader.IsDBNull(7) ? string.Empty : reader.GetString(7),
                Password = reader.IsDBNull(8) ? string.Empty : SecretProtector.Unprotect((byte[])reader.GetValue(8)),
                IntegratedSecurity = reader.GetInt32(9) == 1,
                IsReadOnly = reader.GetInt32(10) == 1,
                GroupName = reader.IsDBNull(11) ? string.Empty : reader.GetString(11),
                LastDatabase = reader.IsDBNull(12) ? string.Empty : reader.GetString(12)
            });
        }

        return list;
    }

    /// <summary>插入或更新连接位。</summary>
    public void SaveConnection(ConnectionProfile profile, int sortOrder)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO connection (id, name, db_kind, host, port, database_name, file_path, user_name, password, integrated_security, is_read_only, group_name, last_database, sort_order)
            VALUES ($id, $name, $kind, $host, $port, $database, $file, $user, $password, $integrated, $readOnly, $group, $last, $sort)
            ON CONFLICT(id) DO UPDATE SET
                name = excluded.name,
                db_kind = excluded.db_kind,
                host = excluded.host,
                port = excluded.port,
                database_name = excluded.database_name,
                file_path = excluded.file_path,
                user_name = excluded.user_name,
                password = excluded.password,
                integrated_security = excluded.integrated_security,
                is_read_only = excluded.is_read_only,
                group_name = excluded.group_name,
                last_database = excluded.last_database,
                sort_order = excluded.sort_order
            """;
        cmd.Parameters.AddWithValue("$id", profile.Id);
        cmd.Parameters.AddWithValue("$name", profile.Name);
        cmd.Parameters.AddWithValue("$kind", profile.Kind.ToString());
        cmd.Parameters.AddWithValue("$host", profile.Host);
        cmd.Parameters.AddWithValue("$port", profile.Port);
        cmd.Parameters.AddWithValue("$database", profile.DatabaseName);
        cmd.Parameters.AddWithValue("$file", profile.FilePath);
        cmd.Parameters.AddWithValue("$user", profile.UserName);
        cmd.Parameters.AddWithValue("$password", string.IsNullOrEmpty(profile.Password) ? DBNull.Value : SecretProtector.Protect(profile.Password));
        cmd.Parameters.AddWithValue("$integrated", profile.IntegratedSecurity ? 1 : 0);
        cmd.Parameters.AddWithValue("$readOnly", profile.IsReadOnly ? 1 : 0);
        cmd.Parameters.AddWithValue("$group", profile.GroupName);
        cmd.Parameters.AddWithValue("$last", profile.LastDatabase);
        cmd.Parameters.AddWithValue("$sort", sortOrder);
        cmd.ExecuteNonQuery();
    }

    /// <summary>读取仍打开的查询脚本。</summary>
    public IReadOnlyList<QueryDocument> ListOpenDocuments()
    {
        return ListDocuments("SELECT id, connection_id, sql_text, is_open, sort_order, updated_at FROM query_document WHERE is_open = 1 ORDER BY sort_order");
    }

    /// <summary>读取非空脚本，供历史 SQL 列表使用。</summary>
    public IReadOnlyList<QueryDocument> ListScripts()
    {
        return ListDocuments("SELECT id, connection_id, sql_text, is_open, sort_order, updated_at FROM query_document WHERE trim(sql_text) <> '' ORDER BY updated_at DESC");
    }

    /// <summary>插入或更新查询脚本。</summary>
    public void SaveDocument(QueryDocument document)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO query_document (id, connection_id, sql_text, is_open, sort_order, updated_at)
            VALUES ($id, $connection, $sql, $open, $sort, $updated)
            ON CONFLICT(id) DO UPDATE SET
                connection_id = excluded.connection_id,
                sql_text = excluded.sql_text,
                is_open = excluded.is_open,
                sort_order = excluded.sort_order,
                updated_at = excluded.updated_at
            """;
        cmd.Parameters.AddWithValue("$id", document.Id);
        cmd.Parameters.AddWithValue("$connection", (object?)document.ConnectionId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$sql", document.SqlText);
        cmd.Parameters.AddWithValue("$open", document.IsOpen ? 1 : 0);
        cmd.Parameters.AddWithValue("$sort", document.SortOrder);
        cmd.Parameters.AddWithValue("$updated", document.UpdatedAt.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    /// <summary>删除一条查询脚本。</summary>
    public void DeleteDocument(string id)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "DELETE FROM query_document WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    /// <summary>读取设置。没有记录时返回默认值。</summary>
    public AppSettings LoadSettings()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "SELECT key, value FROM setting";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            map[reader.GetString(0)] = reader.GetString(1);
        }

        var settings = new AppSettings();
        if (map.TryGetValue("TableNodeExtra", out var extra) && Enum.TryParse<TableNodeExtra>(extra, out var extraValue))
        {
            settings.TableNodeExtra = extraValue;
        }

        if (map.TryGetValue("ColumnHeaderMode", out var header) && Enum.TryParse<ColumnHeaderMode>(header, out var headerValue))
        {
            settings.ColumnHeaderMode = headerValue;
        }

        if (map.TryGetValue("FetchMode", out var fetch) && Enum.TryParse<ResultFetchMode>(fetch, out var fetchValue))
        {
            settings.FetchMode = fetchValue;
        }

        if (map.TryGetValue("PageSize", out var page) && int.TryParse(page, out var pageSize))
        {
            settings.PageSize = pageSize;
        }

        if (map.TryGetValue("TopN", out var top) && int.TryParse(top, out var topN))
        {
            settings.TopN = topN;
        }

        if (map.TryGetValue("AllowUnconditionalWrite", out var allow))
        {
            settings.AllowUnconditionalWrite = allow == "1";
        }

        if (map.TryGetValue("CommandTimeoutSeconds", out var timeout) && int.TryParse(timeout, out var seconds))
        {
            settings.CommandTimeoutSeconds = seconds;
        }

        return settings;
    }

    /// <summary>保存设置。</summary>
    public void SaveSettings(AppSettings settings)
    {
        SaveSetting("TableNodeExtra", settings.TableNodeExtra.ToString());
        SaveSetting("ColumnHeaderMode", settings.ColumnHeaderMode.ToString());
        SaveSetting("FetchMode", settings.FetchMode.ToString());
        SaveSetting("PageSize", settings.PageSize.ToString());
        SaveSetting("TopN", settings.TopN.ToString());
        SaveSetting("AllowUnconditionalWrite", settings.AllowUnconditionalWrite ? "1" : "0");
        SaveSetting("CommandTimeoutSeconds", settings.CommandTimeoutSeconds.ToString());
    }

    /// <summary>读取上次活动的查询标签。</summary>
    public string? LoadActiveDocumentId()
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "SELECT active_document_id FROM workspace WHERE id = 1";
        var value = cmd.ExecuteScalar();
        return value is string text && text.Length > 0 ? text : null;
    }

    /// <summary>记下当前活动标签。</summary>
    public void SaveActiveDocumentId(string? documentId)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO workspace (id, active_document_id) VALUES (1, $id)
            ON CONFLICT(id) DO UPDATE SET active_document_id = excluded.active_document_id
            """;
        cmd.Parameters.AddWithValue("$id", (object?)documentId ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    /// <summary>追加一条执行历史。失败时由调用方决定是否忽略。</summary>
    public void AddHistory(string? connectionId, string sql, long elapsedMs, bool failed)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "INSERT INTO query_history (connection_id, executed_at, elapsed_ms, failed, sql_text) VALUES ($connection, $at, $elapsed, $failed, $sql)";
        cmd.Parameters.AddWithValue("$connection", (object?)connectionId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$at", DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$elapsed", elapsedMs);
        cmd.Parameters.AddWithValue("$failed", failed ? 1 : 0);
        cmd.Parameters.AddWithValue("$sql", sql);
        cmd.ExecuteNonQuery();
    }

    /// <inheritdoc />
    public void Dispose() => _connection.Dispose();

    private IReadOnlyList<QueryDocument> ListDocuments(string sql)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = sql;
        using var reader = cmd.ExecuteReader();
        var list = new List<QueryDocument>();
        while (reader.Read())
        {
            list.Add(new QueryDocument
            {
                Id = reader.GetString(0),
                ConnectionId = reader.IsDBNull(1) ? null : reader.GetString(1),
                SqlText = reader.GetString(2),
                IsOpen = reader.GetInt32(3) == 1,
                SortOrder = reader.GetInt32(4),
                UpdatedAt = DateTime.Parse(reader.GetString(5), null, System.Globalization.DateTimeStyles.RoundtripKind)
            });
        }

        return list;
    }

    private void SaveSetting(string key, string value)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO setting (key, value) VALUES ($key, $value)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value
            """;
        cmd.Parameters.AddWithValue("$key", key);
        cmd.Parameters.AddWithValue("$value", value);
        cmd.ExecuteNonQuery();
    }
}
