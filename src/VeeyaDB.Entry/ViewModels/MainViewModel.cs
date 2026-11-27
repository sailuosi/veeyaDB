using System.Collections.ObjectModel;
using System.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VeeyaDB.Basis;
using VeeyaDB.Core;
using VeeyaDB.Entry.Editor;

namespace VeeyaDB.Entry.ViewModels;

/// <summary>
/// 主窗口的视图模型。
/// </summary>
public partial class MainViewModel : ObservableObject
{
    private readonly AppStore _store;
    private readonly Dictionary<string, UserSession> _sessions = [];
    private readonly SessionCatalogCache _catalog = new();

    /// <summary>
    /// 创建主窗口视图模型并恢复上次打开的查询。
    /// </summary>
    public MainViewModel(AppStore store)
    {
        _store = store;
        Settings = store.LoadSettings();
        foreach (var profile in store.ListConnections())
        {
            Nodes.Add(Expandable(new StructureNode { Profile = profile, Title = profile.Name }));
        }

        foreach (var document in store.ListOpenDocuments())
        {
            Tabs.Add(new QueryTabViewModel(document));
        }

        var activeId = store.LoadActiveDocumentId();
        SelectedTab = Tabs.OfType<QueryTabViewModel>().FirstOrDefault(tab => tab.Document.Id == activeId)
            ?? Tabs.FirstOrDefault();
    }

    /// <summary>当前设置。</summary>
    public AppSettings Settings { get; }

    /// <summary>会话级目录缓存，供 SQL 补全使用。</summary>
    public SessionCatalogCache Catalog => _catalog;

    /// <summary>结构树。</summary>
    public ObservableCollection<StructureNode> Nodes { get; } = [];

    /// <summary>工作区标签（查询或表设计）。</summary>
    public ObservableCollection<WorkspaceTabViewModel> Tabs { get; } = [];

    /// <summary>选中的树节点。</summary>
    [ObservableProperty]
    private StructureNode? selectedNode;

    /// <summary>选中的工作区标签。</summary>
    [ObservableProperty]
    private WorkspaceTabViewModel? selectedTab;

    /// <summary>结构树搜索关键字。</summary>
    [ObservableProperty]
    private string searchText = string.Empty;

    /// <summary>底部状态：耗时。</summary>
    [ObservableProperty]
    private string elapsedText = string.Empty;

    /// <summary>底部状态：影响行数。</summary>
    [ObservableProperty]
    private string affectedText = string.Empty;

    /// <summary>消息。</summary>
    [ObservableProperty]
    private string message = string.Empty;

    /// <summary>当前结果，供网格绑定。</summary>
    [ObservableProperty]
    private DataView? resultView;

    /// <summary>当前结果列，供表头和复制使用。</summary>
    public IReadOnlyList<ResultColumn> ResultColumns { get; private set; } = [];

    /// <summary>保存全部打开的脚本和活动标签。</summary>
    public void Flush()
    {
        foreach (var tab in Tabs.OfType<QueryTabViewModel>())
        {
            tab.Document.SqlText = tab.SqlText;
            tab.Document.IsOpen = true;
            tab.Document.UpdatedAt = DateTime.UtcNow;
            _store.SaveDocument(tab.Document);
        }

        var activeQuery = SelectedTab as QueryTabViewModel;
        _store.SaveActiveDocumentId(activeQuery?.Document.Id);
        _store.SaveSettings(Settings);
    }

    /// <summary>
    /// 展开节点时加载子节点。
    /// 连接 → 数据库；数据库 →（PG/MSSQL）模式或（MySQL）表；模式 → 表；SQLite 连接下直接是表。
    /// </summary>
    public async Task LoadTablesAsync(StructureNode node)
    {
        if (node.Loaded || node.IsPlaceholder
            || (node.Profile is null && !node.IsDatabaseNode && !node.IsSchemaNode))
        {
            return;
        }

        var profile = node.Owner;
        if (profile is null)
        {
            return;
        }

        try
        {
            var session = OpenSession(profile);
            node.Children.Clear();

            if (node.Profile is not null)
            {
                if (profile.Kind == DatabaseKind.Sqlite)
                {
                    await LoadObjectChildrenAsync(session, node, profile, catalog: null, schema: null);
                }
                else
                {
                    var names = await session.ListDatabasesAsync(CancellationToken.None);
                    foreach (var name in names)
                    {
                        node.Children.Add(Expandable(new StructureNode
                        {
                            Parent = node,
                            DatabaseName = name,
                            Title = name
                        }));
                    }

                    Message = names.Count == 0 ? "服务器上没有可见的数据库。" : $"已列出 {names.Count} 个数据库。";
                }
            }
            else if (node.IsDatabaseNode)
            {
                var database = node.DatabaseName!;
                if (profile.Kind is DatabaseKind.PostgreSql or DatabaseKind.SqlServer)
                {
                    session.UseDatabase(database);
                    var schemas = await session.ListSchemasAsync(CancellationToken.None);
                    foreach (var schemaName in schemas)
                    {
                        node.Children.Add(Expandable(new StructureNode
                        {
                            Parent = node,
                            DatabaseName = database,
                            SchemaName = schemaName,
                            Title = schemaName
                        }));
                    }

                    Message = schemas.Count == 0 ? "这个库里没有可见的模式。" : $"已列出 {schemas.Count} 个模式。";
                }
                else
                {
                    // MySQL：库下直接是表。
                    await LoadObjectChildrenAsync(session, node, profile, catalog: database, schema: null);
                }
            }
            else if (node.IsSchemaNode)
            {
                var database = node.DatabaseName ?? CurrentDatabase(profile);
                if (!string.IsNullOrWhiteSpace(database)
                    && profile.Kind is DatabaseKind.PostgreSql or DatabaseKind.SqlServer)
                {
                    session.UseDatabase(database);
                }

                await LoadObjectChildrenAsync(session, node, profile, catalog: null, schema: node.SchemaName);
            }

            node.Loaded = true;
        }
        catch (Exception ex)
        {
            node.Children.Clear();
            node.Children.Add(new StructureNode
            {
                Parent = node,
                Title = "加载失败（折叠后重试）",
                IsPlaceholder = true,
                Loaded = true
            });
            // 保持 Loaded=false，折叠再展开时可重试。
            node.Loaded = false;
            Message = ex.GetBaseException().Message;
        }
    }

    /// <summary>在当前节点下挂载表/视图，并写入补全缓存。</summary>
    private async Task LoadObjectChildrenAsync(
        UserSession session,
        StructureNode node,
        ConnectionProfile profile,
        string? catalog,
        string? schema)
    {
        var tables = await session.ListTablesAsync(catalog, schema, CancellationToken.None);
        IReadOnlyList<CatalogObject> views = [];
        try
        {
            views = await session.ListViewsAsync(catalog, schema, CancellationToken.None);
        }
        catch
        {
            // 视图清单失败不挡住表树。
        }

        foreach (var table in tables)
        {
            if (!Matches(table))
            {
                continue;
            }

            node.Children.Add(new StructureNode
            {
                Parent = node,
                DatabaseName = node.DatabaseName ?? catalog,
                SchemaName = schema ?? node.SchemaName,
                Table = table,
                Title = FormatTable(table),
                Loaded = true
            });
        }

        var database = node.DatabaseName ?? catalog ?? CurrentDatabase(profile) ?? string.Empty;
        var catalogSchema = schema ?? string.Empty;
        var objects = tables
            .Select(table => new CatalogObject
            {
                Name = table.Name,
                Schema = table.Schema,
                Comment = table.Comment,
                Kind = CatalogObjectKind.Table
            })
            .Concat(views)
            .ToList();
        _catalog.Invalidate(profile.Slot, database);
        _catalog.PutObjects(profile.Slot, database, catalogSchema, objects);

        Message = node.Children.Count == 0 ? "这里没有表。" : string.Empty;
    }

    /// <summary>构造当前选中连接的补全上下文；没有连接时返回空。</summary>
    public CompletionScope? GetCompletionScope()
    {
        var profile = ResolveQueryProfile();
        if (profile is null)
        {
            return null;
        }

        var selected = SelectedNode;
        var database = ResolveQueryDatabase(profile) ?? string.Empty;
        var schema = selected?.SchemaName
            ?? (selected?.Table is not null ? selected.Parent?.SchemaName : null)
            ?? string.Empty;
        var objects = _catalog.GetObjects(profile.Slot, database, schema);
        var session = OpenSession(profile);
        var mysqlCatalog = profile.Kind == DatabaseKind.MySql ? database : null;
        var objectSchema = profile.Kind is DatabaseKind.PostgreSql or DatabaseKind.SqlServer ? schema : null;
        return new CompletionScope
        {
            Slot = profile.Slot,
            Kind = profile.Kind,
            Database = database,
            Schema = schema,
            Objects = objects,
            Cache = _catalog,
            LoadColumnsAsync = (tableName, ct) => session.ListColumnsAsync(mysqlCatalog, objectSchema, tableName, ct)
        };
    }

    /// <summary>按当前设置刷新已加载表节点的标题。</summary>
    public void RefreshTableTitles()
    {
        foreach (var node in Nodes)
        {
            RefreshTableTitles(node);
        }
    }

    private void RefreshTableTitles(StructureNode node)
    {
        foreach (var child in node.Children)
        {
            if (child.Table is not null)
            {
                child.Title = FormatTable(child.Table);
            }

            RefreshTableTitles(child);
        }
    }

    [RelayCommand]
    private void NewQuery()
    {
        var document = new QueryDocument();
        var owner = SelectedNode?.Owner;
        if (owner is not null)
        {
            document.ConnectionId = owner.Id;
            document.DatabaseName = SelectedNode?.DatabaseName
                ?? (SelectedNode?.Table is not null ? SelectedNode.Parent?.DatabaseName : null)
                ?? CurrentDatabase(owner);
        }

        _store.SaveDocument(document);
        var tab = new QueryTabViewModel(document);
        Tabs.Add(tab);
        SelectedTab = tab;
    }

    /// <summary>把查询页签属性写回配置库。</summary>
    public void SaveQueryTab(QueryTabViewModel tab)
    {
        tab.Document.UpdatedAt = DateTime.UtcNow;
        _store.SaveDocument(tab.Document);
    }

    /// <summary>解析当前查询应使用的连接：页签绑定优先，否则跟左侧树。</summary>
    public ConnectionProfile? ResolveQueryProfile()
    {
        if (SelectedTab is QueryTabViewModel query
            && !string.IsNullOrWhiteSpace(query.Document.ConnectionId))
        {
            var bound = Nodes.FirstOrDefault(node => node.Profile?.Id == query.Document.ConnectionId)?.Profile;
            if (bound is not null)
            {
                return bound;
            }
        }

        return SelectedNode?.Owner ?? Nodes.FirstOrDefault()?.Profile;
    }

    /// <summary>解析当前查询应使用的数据库名。</summary>
    public string? ResolveQueryDatabase(ConnectionProfile profile)
    {
        if (SelectedTab is QueryTabViewModel query
            && !string.IsNullOrWhiteSpace(query.Document.ConnectionId)
            && query.Document.ConnectionId == profile.Id
            && !string.IsNullOrWhiteSpace(query.Document.DatabaseName))
        {
            return query.Document.DatabaseName;
        }

        return SelectedNode?.DatabaseName
            ?? (SelectedNode?.Table is not null ? SelectedNode.Parent?.DatabaseName : null)
            ?? CurrentDatabase(profile);
    }

    /// <summary>列出某连接下的数据库名，供页签设置使用。</summary>
    public async Task<IReadOnlyList<string>> ListDatabasesForProfileAsync(ConnectionProfile profile)
    {
        if (profile.Kind == DatabaseKind.Sqlite)
        {
            return [];
        }

        var session = OpenSession(profile);
        return await session.ListDatabasesAsync(CancellationToken.None);
    }

    /// <summary>关闭工作区标签。查询标签会写回配置库。</summary>
    public void CloseTab(WorkspaceTabViewModel tab, string? editorText)
    {
        if (tab is QueryTabViewModel query)
        {
            if (editorText is not null)
            {
                query.SqlText = editorText;
            }

            query.Document.SqlText = query.SqlText;
            query.Document.IsOpen = false;
            query.Document.UpdatedAt = DateTime.UtcNow;
            _store.SaveDocument(query.Document);
        }

        Tabs.Remove(tab);
        if (SelectedTab == tab)
        {
            SelectedTab = Tabs.LastOrDefault();
        }
    }

    [RelayCommand]
    private void NewConnection()
    {
        var dialog = new ConnectionWindow();
        if (dialog.ShowDialog() != true || dialog.Profile is null)
        {
            return;
        }

        _store.SaveConnection(dialog.Profile, Nodes.Count);
        Nodes.Add(Expandable(new StructureNode { Profile = dialog.Profile, Title = dialog.Profile.Name }));
    }

    [RelayCommand]
    private void EditConnection()
    {
        var node = ConnectionNode(SelectedNode);
        if (node?.Profile is null)
        {
            return;
        }

        var dialog = new ConnectionWindow(node.Profile) { Owner = System.Windows.Application.Current.MainWindow };
        if (dialog.ShowDialog() != true || dialog.Profile is null)
        {
            return;
        }

        var updated = dialog.Profile;
        _store.SaveConnection(updated, Nodes.IndexOf(node));
        CloseSession(node.Profile.Id);
        Catalog.Invalidate(updated.Slot);
        node.Profile = updated;
        node.Title = updated.Name;
        node.Loaded = false;
        node.Children.Clear();
        Expandable(node);
        Message = $"已更新连接「{updated.Name}」。";
    }

    [RelayCommand]
    private void CopyConnection()
    {
        var node = ConnectionNode(SelectedNode);
        if (node?.Profile is null)
        {
            return;
        }

        var source = node.Profile;
        var copy = new ConnectionProfile
        {
            Name = source.Name + " 副本",
            Kind = source.Kind,
            Host = source.Host,
            Port = source.Port,
            DatabaseName = source.DatabaseName,
            FilePath = source.FilePath,
            UserName = source.UserName,
            Password = source.Password,
            IntegratedSecurity = source.IntegratedSecurity,
            IsReadOnly = source.IsReadOnly,
            GroupName = source.GroupName
        };
        _store.SaveConnection(copy, Nodes.Count);
        Nodes.Add(Expandable(new StructureNode { Profile = copy, Title = copy.Name }));
        Message = $"已复制连接「{copy.Name}」。";
    }

    [RelayCommand]
    private void DeleteConnection()
    {
        var node = ConnectionNode(SelectedNode);
        if (node?.Profile is null)
        {
            return;
        }

        var name = node.Profile.Name;
        var confirm = System.Windows.MessageBox.Show(
            $"确定删除连接「{name}」？此操作不可恢复。",
            "veeyaDB",
            System.Windows.MessageBoxButton.OKCancel,
            System.Windows.MessageBoxImage.Warning);
        if (confirm != System.Windows.MessageBoxResult.OK)
        {
            return;
        }

        var slot = node.Profile.Slot;
        var id = node.Profile.Id;
        CloseSession(id);
        Catalog.Invalidate(slot);
        _store.DeleteConnection(id);
        Nodes.Remove(node);
        if (SelectedNode == node)
        {
            SelectedNode = null;
        }

        Message = $"已删除连接「{name}」。";
    }

    private static StructureNode? ConnectionNode(StructureNode? node) =>
        node is { IsConnectionNode: true } ? node : null;

    private void CloseSession(string profileId)
    {
        if (_sessions.Remove(profileId, out var session))
        {
            session.Dispose();
        }
    }

    [RelayCommand]
    private async Task ExecuteAsync()
    {
        if (SelectedTab is not QueryTabViewModel queryTab)
        {
            Message = "请先打开或选中一个查询标签。";
            return;
        }

        var profile = ResolveQueryProfile();
        if (profile is null)
        {
            Message = "先选择一个连接，或在页签上设置默认连接。";
            return;
        }

        var confirmAll = true;
        if (Settings.FetchMode == ResultFetchMode.All)
        {
            confirmAll = System.Windows.MessageBox.Show("取数方式是全部，可能一次载入很多行。继续执行？", "veeyaDB", System.Windows.MessageBoxButton.OKCancel) == System.Windows.MessageBoxResult.OK;
            if (!confirmAll)
            {
                return;
            }
        }

        try
        {
            queryTab.Document.SqlText = queryTab.SqlText;
            queryTab.Document.UpdatedAt = DateTime.UtcNow;
            _store.SaveDocument(queryTab.Document);
            var session = OpenSession(profile);
            var database = ResolveQueryDatabase(profile);
            if (!string.IsNullOrWhiteSpace(database)
                && profile.Kind is DatabaseKind.PostgreSql or DatabaseKind.SqlServer or DatabaseKind.MySql)
            {
                session.UseDatabase(database);
            }

            var results = await session.ExecuteAsync(queryTab.SqlText, Settings, confirmAll, CancellationToken.None);
            var table = results.LastOrDefault();
            ShowResult(table);
            if (table is not null)
            {
                ElapsedText = $"{table.Elapsed.TotalMilliseconds:0} ms";
                AffectedText = table.Rewritten ? $"{table.AffectedRows} 行" : $"{table.AffectedRows} 行（未按取数方式改写）";
                _store.AddHistory(profile.Id, queryTab.SqlText, (long)table.Elapsed.TotalMilliseconds, failed: false);
            }
        }
        catch (Exception ex)
        {
            Message = ex is VeeyaException veeya ? veeya.Message : ex.Message;
            try
            {
                _store.AddHistory(profile.Id, queryTab.SqlText, 0, failed: true);
            }
            catch
            {
                // 历史写入失败不挡住错误提示。
            }
        }
    }

    /// <summary>从表节点打开表设计标签。</summary>
    [RelayCommand]
    private async Task DesignTableAsync()
    {
        var node = SelectedNode;
        if (node?.Table is null)
        {
            Message = "请先选择一张表。";
            return;
        }

        var profile = node.Owner;
        if (profile is null)
        {
            Message = "找不到该表所属的连接。";
            return;
        }

        var existing = Tabs.OfType<TableDesignTabViewModel>()
            .FirstOrDefault(tab => ReferenceEquals(tab.TableNode, node));
        if (existing is not null)
        {
            SelectedTab = existing;
            return;
        }

        try
        {
            var session = OpenSession(profile);
            var catalog = node.DatabaseName;
            if (profile.Kind is DatabaseKind.PostgreSql or DatabaseKind.SqlServer
                && !string.IsNullOrWhiteSpace(catalog))
            {
                session.UseDatabase(catalog);
            }

            var schema = node.SchemaName ?? node.Table.Schema;
            var mysqlCatalog = profile.Kind == DatabaseKind.MySql ? catalog : null;
            var model = await session.LoadTableDesignAsync(
                mysqlCatalog,
                string.IsNullOrWhiteSpace(schema) ? null : schema,
                node.Table.Name,
                node.Table.Comment,
                CancellationToken.None);

            var tab = new TableDesignTabViewModel(
                profile,
                node,
                model,
                OpenSession,
                text => Message = text,
                () => AfterTableDesignSaved(node, profile));
            Tabs.Add(tab);
            SelectedTab = tab;
            Message = profile.IsReadOnly
                ? "已打开表设计（只读连接，不能保存）。"
                : $"已打开「{model.QualifiedName}」的设计页。";
        }
        catch (Exception ex)
        {
            Message = ex.GetBaseException().Message;
        }
    }

    /// <summary>保存表设计：差异 → 确认 → 执行。</summary>
    public async Task SaveTableDesignAsync(TableDesignTabViewModel tab)
    {
        if (!tab.CanEdit)
        {
            Message = "只读连接不能保存表结构变更。";
            return;
        }

        ScriptBatch batch;
        try
        {
            batch = tab.BuildBatch();
        }
        catch (Exception ex)
        {
            Message = ex.GetBaseException().Message;
            return;
        }

        if (batch.IsEmpty)
        {
            Message = "没有结构变更。";
            return;
        }

        var dialog = new DdlConfirmWindow(batch.CombinedText)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        if (dialog.ShowDialog() != true || !dialog.Confirmed)
        {
            return;
        }

        var result = await tab.ApplyAsync(batch);
        if (result.Succeeded)
        {
            Message = $"已执行 {result.ExecutedCount} 条 DDL。";
            AfterTableDesignSaved(tab.TableNode, tab.Profile);
        }
        else
        {
            var done = result.ExecutedCount > 0
                ? $"已执行 {result.ExecutedCount} 条后失败（不会自动回滚）。"
                : "执行失败。";
            Message = $"{done} {result.ErrorMessage}";
        }
    }

    private void AfterTableDesignSaved(StructureNode node, ConnectionProfile profile)
    {
        var database = node.DatabaseName
            ?? (profile.Kind == DatabaseKind.Sqlite ? string.Empty : CurrentDatabase(profile));
        Catalog.Invalidate(profile.Slot, string.IsNullOrWhiteSpace(database) ? null : database);
        if (node.Table is not null)
        {
            node.Title = FormatTable(node.Table);
        }

        // 父节点允许折叠后再展开以重载表清单（改名后）。
        var parent = node.Parent;
        if (parent is not null)
        {
            parent.Loaded = false;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        foreach (var session in _sessions.Values)
        {
            session.Cancel();
        }

        Message = "已取消等待。";
    }

    [RelayCommand]
    private void ShowHistory()
    {
        var dialog = new HistoryWindow(_store.ListScripts());
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        if (dialog.Deleted is not null)
        {
            _store.DeleteDocument(dialog.Deleted.Id);
            var open = Tabs.OfType<QueryTabViewModel>().FirstOrDefault(tab => tab.Document.Id == dialog.Deleted.Id);
            if (open is not null)
            {
                Tabs.Remove(open);
            }
        }

        if (dialog.ScriptToOpen is not null)
        {
            var existing = Tabs.OfType<QueryTabViewModel>().FirstOrDefault(tab => tab.Document.Id == dialog.ScriptToOpen.Id);
            if (existing is null)
            {
                dialog.ScriptToOpen.IsOpen = true;
                existing = new QueryTabViewModel(dialog.ScriptToOpen);
                Tabs.Add(existing);
            }

            SelectedTab = existing;
        }
    }

    [RelayCommand]
    private void SetFetchMode(ResultFetchMode mode)
    {
        Settings.FetchMode = mode;
        _store.SaveSettings(Settings);
    }

    [RelayCommand]
    private void SetHeaderMode(ColumnHeaderMode mode)
    {
        Settings.ColumnHeaderMode = mode;
        _store.SaveSettings(Settings);
        OnPropertyChanged(nameof(Settings));
    }

    partial void OnSearchTextChanged(string value)
    {
        foreach (var node in Nodes)
        {
            ReloadLoaded(node);
        }
    }

    private void ReloadLoaded(StructureNode node)
    {
        if (node.Loaded && (node.Profile is not null || node.IsDatabaseNode || node.IsSchemaNode))
        {
            node.Loaded = false;
            _ = LoadTablesAsync(node);
        }

        foreach (var child in node.Children.ToList())
        {
            ReloadLoaded(child);
        }
    }

    private static string CurrentDatabase(ConnectionProfile profile) =>
        string.IsNullOrWhiteSpace(profile.LastDatabase) ? profile.DatabaseName : profile.LastDatabase;

    private static StructureNode Expandable(StructureNode node)
    {
        node.Children.Add(new StructureNode { Title = "加载中…", IsPlaceholder = true, Loaded = true });
        return node;
    }

    private UserSession OpenSession(ConnectionProfile profile)
    {
        if (_sessions.TryGetValue(profile.Id, out var existing))
        {
            return existing;
        }

        var session = UserSession.Open(profile);
        _sessions[profile.Id] = session;
        return session;
    }

    private bool Matches(TableNode table)
    {
        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }

        return table.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
            || table.Comment.Contains(SearchText, StringComparison.OrdinalIgnoreCase);
    }

    private string FormatTable(TableNode table)
    {
        var extra = Settings.TableNodeExtra switch
        {
            TableNodeExtra.Comment => table.Comment,
            TableNodeExtra.Size => table.SizeBytes is null ? "—" : $"{table.SizeBytes.Value / 1024.0:0} KB",
            _ => table.RowCount is null ? string.Empty : table.RowCountEstimated ? $"{table.RowCount}（估算）" : table.RowCount.ToString()
        };
        var name = string.IsNullOrEmpty(table.Schema) ? table.Name : $"{table.Schema}.{table.Name}";
        return string.IsNullOrEmpty(extra) ? name : $"{name}  {extra}";
    }

    private void ShowResult(ResultTable? table)
    {
        ResultColumns = table?.Columns ?? [];
        if (table is null || table.Columns.Count == 0)
        {
            ResultView = null;
            return;
        }

        var data = new DataTable();
        foreach (var column in table.Columns)
        {
            data.Columns.Add(column.Name, typeof(object));
        }

        foreach (var row in table.Rows)
        {
            data.Rows.Add(row.ToArray());
        }

        ResultView = data.DefaultView;
    }
}
