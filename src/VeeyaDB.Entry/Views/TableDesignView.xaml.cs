using System.Windows.Controls;
using VeeyaDB.Entry.ViewModels;

namespace VeeyaDB.Entry.Views;

/// <summary>
/// 表设计页。保存走确认对话框，由主窗口消息区反馈结果。
/// </summary>
public partial class TableDesignView : UserControl
{
    /// <summary>请求主窗口执行保存（含确认）。</summary>
    public event EventHandler? SaveRequested;

    public TableDesignView()
    {
        InitializeComponent();
    }

    private void OnSave(object sender, RoutedEventArgs e) => SaveRequested?.Invoke(this, EventArgs.Empty);

    private void OnMetaChanged(object sender, TextChangedEventArgs e)
    {
        if (DataContext is TableDesignTabViewModel tab)
        {
            tab.NotifyMetaChanged();
        }
    }
}
