using VeeyaDB.Core;

namespace VeeyaDB.Entry;

/// <summary>
/// 已保存 SQL 脚本的列表。
/// </summary>
public partial class HistoryWindow : HandyControl.Controls.Window
{
    /// <summary>要加载的脚本。</summary>
    public QueryDocument? ScriptToOpen { get; private set; }

    /// <summary>要删除的脚本。</summary>
    public QueryDocument? Deleted { get; private set; }

    /// <summary>用脚本列表创建窗口。</summary>
    public HistoryWindow(IReadOnlyList<QueryDocument> scripts)
    {
        InitializeComponent();
        ScriptList.ItemsSource = scripts.Select(script => new ScriptRow(script)).ToList();
    }

    private void LoadScript(object sender, RoutedEventArgs e)
    {
        if (ScriptList.SelectedItem is ScriptRow row)
        {
            ScriptToOpen = row.Document;
            DialogResult = true;
        }
    }

    private void DeleteScript(object sender, RoutedEventArgs e)
    {
        if (ScriptList.SelectedItem is not ScriptRow row)
        {
            return;
        }

        if (MessageBox.Show("删除这条已保存的 SQL？", "veeyaDB", MessageBoxButton.OKCancel) != MessageBoxResult.OK)
        {
            return;
        }

        Deleted = row.Document;
        DialogResult = true;
    }

    private sealed class ScriptRow(QueryDocument document)
    {
        public QueryDocument Document { get; } = document;

        public string Summary
        {
            get
            {
                var text = document.SqlText.ReplaceLineEndings(" ");
                return text.Length <= 80 ? text : text[..80];
            }
        }
    }
}
