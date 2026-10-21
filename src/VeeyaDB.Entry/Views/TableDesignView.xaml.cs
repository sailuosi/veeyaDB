using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using VeeyaDB.Core;
using VeeyaDB.Entry.ViewModels;

namespace VeeyaDB.Entry.Views;

/// <summary>
/// 表设计页。保存走确认对话框，由主窗口消息区反馈结果。
/// </summary>
public partial class TableDesignView : UserControl
{
    private TableDesignTabViewModel? _tab;
    private INotifyCollectionChanged? _columns;

    /// <summary>请求主窗口执行保存（含确认）。</summary>
    public event EventHandler? SaveRequested;

    public TableDesignView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_tab is not null)
        {
            _tab.PropertyChanged -= OnTabPropertyChanged;
            _tab = null;
        }

        UnhookColumns();
        _tab = DataContext as TableDesignTabViewModel;
        if (_tab is not null)
        {
            _tab.PropertyChanged += OnTabPropertyChanged;
            HookColumns(_tab.Columns);
        }

        Dispatcher.BeginInvoke(RenumberRows);
    }

    private void OnTabPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TableDesignTabViewModel.Columns)
            or nameof(TableDesignTabViewModel.Draft))
        {
            if (_tab is not null)
            {
                HookColumns(_tab.Columns);
            }

            Dispatcher.BeginInvoke(RenumberRows);
        }
    }

    private void HookColumns(INotifyCollectionChanged columns)
    {
        UnhookColumns();
        _columns = columns;
        _columns.CollectionChanged += OnColumnsChanged;
    }

    private void UnhookColumns()
    {
        if (_columns is null)
        {
            return;
        }

        _columns.CollectionChanged -= OnColumnsChanged;
        _columns = null;
    }

    private void OnColumnsChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        Dispatcher.BeginInvoke(RenumberRows);

    private void OnSave(object sender, RoutedEventArgs e) => SaveRequested?.Invoke(this, EventArgs.Empty);

    private void OnMetaChanged(object sender, TextChangedEventArgs e)
    {
        if (DataContext is TableDesignTabViewModel tab)
        {
            tab.NotifyMetaChanged();
        }
    }

    private void OnLoadingRow(object sender, DataGridRowEventArgs e)
    {
        e.Row.Header = (e.Row.GetIndex() + 1).ToString();
    }

    private void OnEditColumn(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: ColumnDesignModel column })
        {
            return;
        }

        if (DataContext is not TableDesignTabViewModel tab)
        {
            return;
        }

        var draft = column.Clone();
        var dialog = new ColumnDesignWindow(draft, tab.DataTypes, tab.CanEdit)
        {
            Owner = Window.GetWindow(this)
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        column.CopyEditableFrom(dialog.Result);
        RefreshColumnItem(column);
        tab.NotifyColumnsChanged();
        RenumberRows();
    }

    private void OnTypeComboSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is not ComboBox { IsDropDownOpen: true, SelectedItem: string selected, DataContext: ColumnDesignModel column })
        {
            return;
        }

        ApplyTypeToColumn(column, selected, sender as ComboBox);
    }

    private void OnTypeComboLostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not ComboBox { DataContext: ColumnDesignModel column } combo)
        {
            return;
        }

        ApplyTypeToColumn(column, combo.Text, combo);
    }

    private void ApplyTypeToColumn(ColumnDesignModel column, string? typeText, ComboBox? combo)
    {
        if (DataContext is not TableDesignTabViewModel { CanEdit: true } tab)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(typeText))
        {
            return;
        }

        var before = column.ResolveTypeFull();
        column.ApplyTypeText(typeText);
        if (combo is not null)
        {
            combo.Text = column.DataType;
        }

        if (!string.Equals(before, column.ResolveTypeFull(), StringComparison.Ordinal))
        {
            RefreshColumnItem(column);
            tab.NotifyColumnsChanged();
        }
    }

    private void RefreshColumnItem(ColumnDesignModel column)
    {
        if (DataContext is not TableDesignTabViewModel tab)
        {
            return;
        }

        var index = tab.Columns.IndexOf(column);
        if (index < 0)
        {
            return;
        }

        // 触发行刷新，使长度/精度等列同步显示。
        tab.Columns.RemoveAt(index);
        tab.Columns.Insert(index, column);
        Dispatcher.BeginInvoke(RenumberRows);
    }

    private void RenumberRows()
    {
        for (var i = 0; i < ColumnsGrid.Items.Count; i++)
        {
            if (ColumnsGrid.ItemContainerGenerator.ContainerFromIndex(i) is DataGridRow row)
            {
                row.Header = (i + 1).ToString();
            }
        }
    }
}
