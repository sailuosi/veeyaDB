using System.Data;
using System.Globalization;
using mooSQL.data;
using VeeyaDB.Basis;

namespace VeeyaDB.Core;

/// <summary>
/// 程序目录中的 SQLite 配置库，固定使用 0 号连接位。
/// </summary>
public sealed class AppStore
{
    /// <summary>
    /// 打开或创建配置库，并挂到 0 号连接位。
    /// </summary>
    public AppStore(string databaseFile)
    {
        DBCash.MountConfig(databaseFile);
    }

    /// <summary>创建表，并给旧数据补上连接位编号。</summary>
    public void Initialize()
    {
        Execute("""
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
                sort_order INTEGER NOT NULL,
                slot INTEGER
            )
            """);
        Execute("""
            CREATE TABLE IF NOT EXISTS query_document (
                id TEXT PRIMARY KEY,
                connection_id TEXT,
                database_name TEXT,
                title TEXT,
                sql_text TEXT NOT NULL,
                is_open INTEGER NOT NULL,
                sort_order INTEGER NOT NULL,
                updated_at TEXT NOT NULL
            )
            """);
        Execute("""
            CREATE TABLE IF NOT EXISTS workspace (
                id INTEGER PRIMARY KEY CHECK (id = 1),
                active_connection_id TEXT,
                active_document_id TEXT
            )
            """);
        Execute("""
            CREATE TABLE IF NOT EXISTS setting (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            )
            """);
        Execute("""
            CREATE TABLE IF NOT EXISTS query_history (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                connection_id TEXT,
                executed_at TEXT NOT NULL,
                elapsed_ms INTEGER,
                failed INTEGER NOT NULL,
                sql_text TEXT NOT NULL
            )
            """);
        EnsureSlotColumn();
        EnsureQueryDocumentColumns();
    }

    /// <summary>读取全部连接位。</summary>
    public IReadOnlyList<ConnectionProfile> ListConnections()
    {
        var table = Kit().exeQuery("SELECT id, name, db_kind, host, port, database_name, file_path, user_name, password, integrated_security, is_read_only, group_name, last_database, slot FROM connection ORDER BY slot, name");
        var list = new List<ConnectionProfile>();
        foreach (DataRow row in table.Rows)
        {
            list.Add(new ConnectionProfile
            {
                Id = Text(row, "id"),
                Name = Text(row, "name"),
                Kind = Enum.Parse<DatabaseKind>(Text(row, "db_kind")),
                Host = Text(row, "host"),
                Port = Int(row, "port"),
                DatabaseName = Text(row, "database_name"),
                FilePath = Text(row, "file_path"),
                UserName = Text(row, "user_name"),
                Password = Bytes(row, "password") is { Length: > 0 } password ? SecretProtector.Unprotect(password) : string.Empty,
                IntegratedSecurity = Int(row, "integrated_security") == 1,
                IsReadOnly = Int(row, "is_read_only") == 1,
                GroupName = Text(row, "group_name"),
                LastDatabase = Text(row, "last_database"),
                Slot = Int(row, "slot")
            });
        }

        return list;
    }

    /// <summary>插入或更新连接位。没有编号时从 100 起分配。</summary>
    public void SaveConnection(ConnectionProfile profile, int sortOrder)
    {
        if (profile.Slot < DBCash.DynamicStart)
        {
            profile.Slot = NextSlot();
        }

        var password = string.IsNullOrEmpty(profile.Password) ? null : SecretProtector.Protect(profile.Password);
        var existing = Kit().select("id").from("connection").where("id", profile.Id).query();
        var kit = Kit().setTable("connection")
            .set("name", profile.Name)
            .set("db_kind", profile.Kind.ToString())
            .set("host", profile.Host)
            .set("port", profile.Port)
            .set("database_name", profile.DatabaseName)
            .set("file_path", profile.FilePath)
            .set("user_name", profile.UserName)
            .set("password", password ?? (object)DBNull.Value)
            .set("integrated_security", profile.IntegratedSecurity ? 1 : 0)
            .set("is_read_only", profile.IsReadOnly ? 1 : 0)
            .set("group_name", profile.GroupName)
            .set("last_database", profile.LastDatabase)
            .set("sort_order", sortOrder)
            .set("slot", profile.Slot);
        if (existing.Rows.Count == 0)
        {
            kit.set("id", profile.Id).doInsert();
        }
        else
        {
            kit.where("id", profile.Id).doUpdate();
        }
    }

    /// <summary>删除一条连接位。</summary>
    public void DeleteConnection(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return;
        }

        Kit().setTable("connection").where("id", id).doDelete();
    }

    /// <summary>读取仍打开的查询脚本。</summary>
    public IReadOnlyList<QueryDocument> ListOpenDocuments()
    {
        return ListDocuments("SELECT id, connection_id, database_name, title, sql_text, is_open, sort_order, updated_at FROM query_document WHERE is_open = 1 ORDER BY sort_order");
    }

    /// <summary>读取非空脚本，供历史 SQL 列表使用。</summary>
    public IReadOnlyList<QueryDocument> ListScripts()
    {
        return ListDocuments("SELECT id, connection_id, database_name, title, sql_text, is_open, sort_order, updated_at FROM query_document WHERE trim(sql_text) <> '' ORDER BY updated_at DESC");
    }

    /// <summary>插入或更新查询脚本。</summary>
    public void SaveDocument(QueryDocument document)
    {
        var existing = Kit().select("id").from("query_document").where("id", document.Id).query();
        var kit = Kit().setTable("query_document")
            .set("connection_id", (object?)document.ConnectionId ?? DBNull.Value)
            .set("database_name", (object?)document.DatabaseName ?? DBNull.Value)
            .set("title", document.Title ?? string.Empty)
            .set("sql_text", document.SqlText)
            .set("is_open", document.IsOpen ? 1 : 0)
            .set("sort_order", document.SortOrder)
            .set("updated_at", document.UpdatedAt.ToString("O", CultureInfo.InvariantCulture));
        if (existing.Rows.Count == 0)
        {
            kit.set("id", document.Id).doInsert();
        }
        else
        {
            kit.where("id", document.Id).doUpdate();
        }
    }

    /// <summary>删除一条查询脚本。</summary>
    public void DeleteDocument(string id)
    {
        Kit().setTable("query_document").where("id", id).doDelete();
    }

    /// <summary>读取设置。没有记录时返回默认值。</summary>
    public AppSettings LoadSettings()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var table = Kit().exeQuery("SELECT key, value FROM setting");
        foreach (DataRow row in table.Rows)
        {
            map[Text(row, "key")] = Text(row, "value");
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
        var table = Kit().exeQuery("SELECT active_document_id FROM workspace WHERE id = 1");
        if (table.Rows.Count == 0)
        {
            return null;
        }

        var text = Text(table.Rows[0], "active_document_id");
        return text.Length == 0 ? null : text;
    }

    /// <summary>记下当前活动标签。</summary>
    public void SaveActiveDocumentId(string? documentId)
    {
        var existing = Kit().select("id").from("workspace").where("id", 1).query();
        if (existing.Rows.Count == 0)
        {
            Kit().setTable("workspace").set("id", 1).set("active_document_id", (object?)documentId ?? DBNull.Value).doInsert();
        }
        else
        {
            Kit().setTable("workspace").set("active_document_id", (object?)documentId ?? DBNull.Value).where("id", 1).doUpdate();
        }
    }

    /// <summary>追加一条执行历史。</summary>
    public void AddHistory(string? connectionId, string sql, long elapsedMs, bool failed)
    {
        Kit().setTable("query_history")
            .set("connection_id", (object?)connectionId ?? DBNull.Value)
            .set("executed_at", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture))
            .set("elapsed_ms", elapsedMs)
            .set("failed", failed ? 1 : 0)
            .set("sql_text", sql)
            .doInsert();
    }

    private void EnsureSlotColumn()
    {
        var info = Kit().exeQuery("PRAGMA table_info(connection)");
        var hasSlot = false;
        foreach (DataRow row in info.Rows)
        {
            if (string.Equals(Text(row, "name"), "slot", StringComparison.OrdinalIgnoreCase))
            {
                hasSlot = true;
                break;
            }
        }

        if (!hasSlot)
        {
            Execute("ALTER TABLE connection ADD COLUMN slot INTEGER");
        }

        var missing = Kit().exeQuery("SELECT id FROM connection WHERE slot IS NULL OR slot < 100 ORDER BY sort_order, name");
        var next = NextSlot();
        foreach (DataRow row in missing.Rows)
        {
            Kit().setTable("connection").set("slot", next).where("id", Text(row, "id")).doUpdate();
            next++;
        }
    }

    private int NextSlot()
    {
        var table = Kit().exeQuery("SELECT MAX(slot) AS slot FROM connection");
        var max = table.Rows.Count == 0 ? 0 : Int(table.Rows[0], "slot");
        return max < DBCash.DynamicStart ? DBCash.DynamicStart : max + 1;
    }

    private IReadOnlyList<QueryDocument> ListDocuments(string sql)
    {
        var table = Kit().exeQuery(sql);
        var list = new List<QueryDocument>();
        foreach (DataRow row in table.Rows)
        {
            list.Add(new QueryDocument
            {
                Id = Text(row, "id"),
                ConnectionId = Text(row, "connection_id") is { Length: > 0 } connection ? connection : null,
                DatabaseName = Text(row, "database_name") is { Length: > 0 } database ? database : null,
                Title = Text(row, "title"),
                SqlText = Text(row, "sql_text"),
                IsOpen = Int(row, "is_open") == 1,
                SortOrder = Int(row, "sort_order"),
                UpdatedAt = DateTime.Parse(Text(row, "updated_at"), null, DateTimeStyles.RoundtripKind)
            });
        }

        return list;
    }

    private void EnsureQueryDocumentColumns()
    {
        var info = Kit().exeQuery("PRAGMA table_info(query_document)");
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (DataRow row in info.Rows)
        {
            columns.Add(Text(row, "name"));
        }

        if (!columns.Contains("database_name"))
        {
            Execute("ALTER TABLE query_document ADD COLUMN database_name TEXT");
        }

        if (!columns.Contains("title"))
        {
            Execute("ALTER TABLE query_document ADD COLUMN title TEXT");
        }
    }

    private void SaveSetting(string key, string value)
    {
        var existing = Kit().select("key").from("setting").where("key", key).query();
        if (existing.Rows.Count == 0)
        {
            Kit().setTable("setting").set("key", key).set("value", value).doInsert();
        }
        else
        {
            Kit().setTable("setting").set("value", value).where("key", key).doUpdate();
        }
    }

    private static SQLBuilder Kit() => DBCash.useSQL(DBCash.ConfigPosition);

    private static void Execute(string sql) => Kit().exeNonQuery(sql);

    private static string Text(DataRow row, string column) =>
        row.IsNull(column) ? string.Empty : Convert.ToString(row[column]) ?? string.Empty;

    private static int Int(DataRow row, string column) =>
        row.IsNull(column) ? 0 : Convert.ToInt32(row[column], CultureInfo.InvariantCulture);

    private static byte[]? Bytes(DataRow row, string column)
    {
        if (row.IsNull(column))
        {
            return null;
        }

        return row[column] as byte[];
    }
}
