using CommunityToolkit.Mvvm.ComponentModel;
using VeeyaDB.Core;

namespace VeeyaDB.Entry.ViewModels;

/// <summary>
/// 一个查询标签。
/// </summary>
public partial class QueryTabViewModel : WorkspaceTabViewModel
{
    /// <summary>
    /// 从已保存的脚本创建标签。
    /// </summary>
    public QueryTabViewModel(QueryDocument document)
    {
        Document = document;
        sqlText = document.SqlText;
    }

    /// <summary>配置库中的脚本。</summary>
    public QueryDocument Document { get; }

    [ObservableProperty]
    private string sqlText;

    /// <inheritdoc />
    public override string Title =>
        string.IsNullOrWhiteSpace(SqlText)
            ? "查询"
            : SqlText.Trim().Split('\n', '\r')[0][..Math.Min(24, SqlText.Trim().Split('\n', '\r')[0].Length)];

    partial void OnSqlTextChanged(string value)
    {
        Document.SqlText = value;
        OnPropertyChanged(nameof(Title));
    }
}
