using System.Data;
using System.Text;
using System.Windows.Controls;
using VeeyaDB.Basis;
using VeeyaDB.Entry.Editor;
using VeeyaDB.Entry.ViewModels;

namespace VeeyaDB.Entry;

/// <summary>
/// 主窗口。代码隐藏只转发编辑器和网格做不到的事件。
/// </summary>
public partial class MainWindow : HandyControl.Controls.Window
{
    private readonly MainViewModel _model;
    private readonly SqlCompletionHost _completion;
    private QueryTabViewModel? _editing;

    /// <summary>
    /// 使用已经装好的视图模型创建主窗口。
    /// </summary>
    public MainWindow(MainViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
        _completion = new SqlCompletionHost(Editor, model);
        Editor.TextChanged += (_, _) =>
        {
            if (_editing is not null)
            {
                _editing.SqlText = Editor.Text;
            }
        };
        SyncWorkspace(model.SelectedTab);
        ApplyHighlighting();
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_editing is not null)
        {
            _editing.SqlText = Editor.Text;
        }

        _model.Flush();
    }

    private async void OnNodeExpanded(object sender, RoutedEventArgs e)
    {
        if (sender is TreeViewItem item && item.DataContext is StructureNode node)
        {
            await _model.LoadTablesAsync(node);
        }
    }

    private void OnNodeCollapsed(object sender, RoutedEventArgs e)
    {
        if (sender is not TreeViewItem item || item.DataContext is not StructureNode node)
        {
            return;
        }

        // 仅处理连接/库/模式节点；加载失败后折叠再展开可重试。
        if (node.IsPlaceholder || node.Table is not null)
        {
            return;
        }

        if (node.Profile is null && !node.IsDatabaseNode && !node.IsSchemaNode)
        {
            return;
        }

        if (!node.Loaded)
        {
            node.Children.Clear();
            node.Children.Add(new StructureNode
            {
                Parent = node,
                Title = "加载中…",
                IsPlaceholder = true,
                Loaded = true
            });
        }
    }

    private void OnNodeSelected(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        _model.SelectedNode = e.NewValue as StructureNode;
        ApplyHighlighting();
    }

    private void OnTreeRightButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is TreeViewItem item)
        {
            item.IsSelected = true;
            item.Focus();
        }
    }

    private void EditConnection(object sender, RoutedEventArgs e) => _model.EditConnectionCommand.Execute(null);

    private void CopyConnection(object sender, RoutedEventArgs e) => _model.CopyConnectionCommand.Execute(null);

    private void DeleteConnection(object sender, RoutedEventArgs e) => _model.DeleteConnectionCommand.Execute(null);

    private void DesignTable(object sender, RoutedEventArgs e) => _model.DesignTableCommand.Execute(null);

    private async void OnDesignSave(object? sender, EventArgs e)
    {
        if (DesignHost.DataContext is TableDesignTabViewModel tab)
        {
            await _model.SaveTableDesignAsync(tab);
        }
    }

    private void CloseTab(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: WorkspaceTabViewModel tab })
        {
            _model.CloseTab(tab, tab == _model.SelectedTab ? Editor.Text : null);
        }
    }

    private void OnTabRightButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is not TabItem item || item.DataContext is not WorkspaceTabViewModel tab)
        {
            return;
        }

        item.IsSelected = true;
        item.Focus();
        var menuKey = tab is QueryTabViewModel ? "QueryTabContextMenu" : "DesignTabContextMenu";
        if (WorkspaceTabs.Resources[menuKey] is ContextMenu menu)
        {
            menu.PlacementTarget = item;
            menu.Tag = tab;
            menu.DataContext = tab;
            menu.IsOpen = true;
            e.Handled = true;
        }
    }

    private void EditQueryTab(object sender, RoutedEventArgs e)
    {
        if (TabFromMenu(sender) is not QueryTabViewModel tab)
        {
            return;
        }

        var connections = _model.Nodes
            .Where(node => node.Profile is not null)
            .Select(node => node.Profile!)
            .ToList();
        var dialog = new QueryTabSettingsWindow(
            tab.Document.Title,
            tab.Document.ConnectionId,
            tab.Document.DatabaseName,
            connections,
            profile => _model.ListDatabasesForProfileAsync(profile))
        {
            Owner = this
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        tab.SetTitle(dialog.TitleText);
        tab.SetConnection(dialog.ConnectionId, dialog.DatabaseName);
        _model.SaveQueryTab(tab);
        ApplyHighlighting();
    }

    private void CloseTabFromMenu(object sender, RoutedEventArgs e)
    {
        if (TabFromMenu(sender) is { } tab)
        {
            _model.CloseTab(tab, tab == _model.SelectedTab ? Editor.Text : null);
        }
    }

    private WorkspaceTabViewModel? TabFromMenu(object sender)
    {
        if (sender is MenuItem { Parent: ContextMenu menu })
        {
            if (menu.Tag is WorkspaceTabViewModel tagged)
            {
                return tagged;
            }

            if (menu.PlacementTarget is FrameworkElement { DataContext: WorkspaceTabViewModel fromTarget })
            {
                return fromTarget;
            }

            if (menu.DataContext is WorkspaceTabViewModel fromMenu)
            {
                return fromMenu;
            }
        }

        return WorkspaceTabs.SelectedItem as WorkspaceTabViewModel;
    }

    private void ApplyHighlighting()
    {
        var kind = _model.ResolveQueryProfile()?.Kind
            ?? _model.SelectedNode?.Owner?.Kind
            ?? _model.Nodes.FirstOrDefault()?.Profile?.Kind;
        Editor.SyntaxHighlighting = SqlHighlighting.For(kind);
    }

    private void OnTabChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_editing is not null)
        {
            _editing.SqlText = Editor.Text;
        }

        SyncWorkspace(_model.SelectedTab);
    }

    private void SyncWorkspace(WorkspaceTabViewModel? tab)
    {
        if (tab is TableDesignTabViewModel design)
        {
            QueryWorkspace.Visibility = Visibility.Collapsed;
            DesignHost.Visibility = Visibility.Visible;
            DesignHost.DataContext = design;
            _editing = null;
            return;
        }

        DesignHost.Visibility = Visibility.Collapsed;
        DesignHost.DataContext = null;
        QueryWorkspace.Visibility = Visibility.Visible;
        LoadEditor(tab as QueryTabViewModel);
    }

    private void LoadEditor(QueryTabViewModel? tab)
    {
        _editing = null;
        Editor.Text = tab?.SqlText ?? string.Empty;
        _editing = tab;
    }

    private void OpenGear(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.ContextMenu is not null)
        {
            button.ContextMenu.PlacementTarget = button;
            button.ContextMenu.IsOpen = true;
        }
    }

    private void OnGeneratingColumn(object? sender, DataGridAutoGeneratingColumnEventArgs e)
    {
        var column = _model.ResultColumns.FirstOrDefault(item => item.Name == e.PropertyName);
        e.Column.Header = FormatHeader(column?.Name ?? e.PropertyName, column?.Comment);
    }

    private string FormatHeader(string name, string? comment)
    {
        var hasComment = !string.IsNullOrWhiteSpace(comment);
        return _model.Settings.ColumnHeaderMode switch
        {
            ColumnHeaderMode.Comment => hasComment ? comment! : name,
            ColumnHeaderMode.EnglishAndComment => hasComment ? $"{name}（{comment}）" : name,
            _ => name
        };
    }

    private void UsePage(object sender, RoutedEventArgs e) => _model.SetFetchModeCommand.Execute(ResultFetchMode.Page);

    private void UseTop(object sender, RoutedEventArgs e)
    {
        _model.SetFetchModeCommand.Execute(ResultFetchMode.TopN);
    }

    private void UseAll(object sender, RoutedEventArgs e) => _model.SetFetchModeCommand.Execute(ResultFetchMode.All);

    private void UseEnglish(object sender, RoutedEventArgs e) => _model.SetHeaderModeCommand.Execute(ColumnHeaderMode.English);

    private void UseBoth(object sender, RoutedEventArgs e) => _model.SetHeaderModeCommand.Execute(ColumnHeaderMode.EnglishAndComment);

    private void UseChinese(object sender, RoutedEventArgs e) => _model.SetHeaderModeCommand.Execute(ColumnHeaderMode.Comment);

    private void CopyColumnName(object sender, RoutedEventArgs e)
    {
        if (ResultGrid.CurrentColumn is DataGridBoundColumn column && column.Binding is System.Windows.Data.Binding binding)
        {
            Clipboard.SetText(binding.Path.Path);
        }
    }

    private void CopyCell(object sender, RoutedEventArgs e)
    {
        if (ResultGrid.CurrentItem is DataRowView row && ResultGrid.CurrentColumn is DataGridBoundColumn column && column.Binding is System.Windows.Data.Binding binding)
        {
            var value = row[binding.Path.Path];
            Clipboard.SetText(value is DBNull or null ? string.Empty : Convert.ToString(value) ?? string.Empty);
        }
    }

    private void CopyRow(object sender, RoutedEventArgs e) => CopyCurrentRow(includeHeader: false);

    private void CopyRowWithHeader(object sender, RoutedEventArgs e) => CopyCurrentRow(includeHeader: true);

    private void CopyCurrentRow(bool includeHeader)
    {
        if (ResultGrid.CurrentItem is not DataRowView row)
        {
            return;
        }

        var builder = new StringBuilder();
        if (includeHeader)
        {
            builder.AppendLine(string.Join('\t', ResultGrid.Columns.Select(column => column.Header?.ToString())));
        }

        var cells = ResultGrid.Columns
            .OfType<DataGridBoundColumn>()
            .Select(column => ((System.Windows.Data.Binding)column.Binding).Path.Path)
            .Select(name => row[name] is DBNull or null ? string.Empty : Convert.ToString(row[name]));
        builder.Append(string.Join('\t', cells));
        Clipboard.SetText(builder.ToString());
    }
}
