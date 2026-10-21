using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VeeyaDB.Basis;
using VeeyaDB.Core;

namespace VeeyaDB.Entry.ViewModels;

/// <summary>
/// 表设计工作区标签。
/// </summary>
public partial class TableDesignTabViewModel : WorkspaceTabViewModel
{
    private TableDesignModel _baseline;

    /// <summary>创建表设计标签。</summary>
    public TableDesignTabViewModel(
        ConnectionProfile profile,
        StructureNode tableNode,
        TableDesignModel baseline,
        Func<ConnectionProfile, UserSession> openSession,
        Action<string> setMessage,
        Action? onSaved)
    {
        Profile = profile;
        TableNode = tableNode;
        _baseline = baseline;
        Draft = baseline.Clone();
        OpenSession = openSession;
        SetMessage = setMessage;
        OnSaved = onSaved;
        DataTypes = CommonDataTypes.For(profile.Kind);
        HookColumnsChanged(Draft.Columns);
    }

    /// <summary>所属连接。</summary>
    public ConnectionProfile Profile { get; }

    /// <summary>树上的表节点。</summary>
    public StructureNode TableNode { get; }

    /// <summary>可编辑草稿。</summary>
    public TableDesignModel Draft { get; private set; }

    /// <summary>常用类型。</summary>
    public IReadOnlyList<string> DataTypes { get; }

    /// <summary>是否可编辑（非只读连接）。</summary>
    public bool CanEdit => !Profile.IsReadOnly && !Draft.IsReadOnly;

    /// <summary>当前列数。</summary>
    public int ColumnCount => Draft.Columns.Count;

    private Func<ConnectionProfile, UserSession> OpenSession { get; }

    private Action<string> SetMessage { get; }

    private Action? OnSaved { get; }

    /// <inheritdoc />
    public override string Title
    {
        get
        {
            var name = string.IsNullOrWhiteSpace(Draft.Schema)
                ? Draft.Name
                : $"{Draft.Schema}.{Draft.Name}";
            return string.IsNullOrWhiteSpace(name) ? "设计表" : $"设计 · {name}";
        }
    }

    /// <summary>列集合（绑定用）。</summary>
    public ObservableCollection<ColumnDesignModel> Columns => Draft.Columns;

    [RelayCommand]
    private void AddColumn()
    {
        if (!CanEdit)
        {
            return;
        }

        var type = DataTypes.FirstOrDefault() ?? "TEXT";
        var column = new ColumnDesignModel
        {
            Name = "NewColumn",
            DataType = type,
            DataTypeFull = type,
            IsNullable = true,
            Position = Draft.Columns.Count
        };
        column.ApplyTypeText(type);
        Draft.Columns.Add(column);
        OnPropertyChanged(nameof(Title));
    }

    [RelayCommand]
    private void RemoveColumn(ColumnDesignModel? column)
    {
        if (!CanEdit || column is null)
        {
            return;
        }

        Draft.Columns.Remove(column);
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        try
        {
            var session = OpenSession(Profile);
            var loaded = await session.LoadTableDesignAsync(
                string.IsNullOrWhiteSpace(Draft.Catalog) ? null : Draft.Catalog,
                string.IsNullOrWhiteSpace(Draft.Schema) ? null : Draft.Schema,
                _baseline.OriginalName,
                TableNode.Table?.Comment,
                CancellationToken.None);
            ReplaceDraft(loaded);
            SetMessage($"已重新加载「{Draft.QualifiedName}」。");
        }
        catch (Exception ex)
        {
            SetMessage(ex.GetBaseException().Message);
        }
    }

    /// <summary>
    /// 生成差异批次。无变更返回空批次。
    /// </summary>
    public ScriptBatch BuildBatch()
    {
        var session = OpenSession(Profile);
        // 保存前刷新草稿上的 Name/Comment 已由绑定写入 Draft
        return session.DiffTableDesign(_baseline, Draft);
    }

    /// <summary>执行已确认的 DDL 批次。</summary>
    public async Task<DdlBatchResult> ApplyAsync(ScriptBatch batch)
    {
        var session = OpenSession(Profile);
        var result = await session.ExecuteDdlBatchAsync(batch, CancellationToken.None);
        if (result.Succeeded)
        {
            var catalog = string.IsNullOrWhiteSpace(Draft.Catalog) ? null : Draft.Catalog;
            var schema = string.IsNullOrWhiteSpace(Draft.Schema) ? null : Draft.Schema;
            var reloaded = await session.LoadTableDesignAsync(
                catalog,
                schema,
                Draft.Name,
                Draft.Comment,
                CancellationToken.None);
            _baseline = reloaded;
            ReplaceDraft(reloaded);
            if (TableNode.Table is not null)
            {
                TableNode.Table.Name = Draft.Name;
                TableNode.Table.Comment = Draft.Comment;
            }

            OnSaved?.Invoke();
        }

        return result;
    }

    /// <summary>通知标题相关属性变更（表名编辑后）。</summary>
    public void NotifyMetaChanged()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Draft));
    }

    /// <summary>列内容变更后刷新计数等。</summary>
    public void NotifyColumnsChanged() => OnPropertyChanged(nameof(ColumnCount));

    private void ReplaceDraft(TableDesignModel model)
    {
        UnhookColumnsChanged(Draft.Columns);
        Draft = model.Clone();
        HookColumnsChanged(Draft.Columns);
        OnPropertyChanged(nameof(Draft));
        OnPropertyChanged(nameof(Columns));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(ColumnCount));
    }

    private void HookColumnsChanged(ObservableCollection<ColumnDesignModel> columns) =>
        columns.CollectionChanged += OnColumnsCollectionChanged;

    private void UnhookColumnsChanged(ObservableCollection<ColumnDesignModel> columns) =>
        columns.CollectionChanged -= OnColumnsCollectionChanged;

    private void OnColumnsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        OnPropertyChanged(nameof(ColumnCount));
}
