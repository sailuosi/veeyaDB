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
    public override string Title
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Document.Title))
            {
                return Document.Title.Trim();
            }

            if (string.IsNullOrWhiteSpace(SqlText))
            {
                return "查询";
            }

            var line = SqlText.Trim().Split('\n', '\r')[0];
            return line.Length <= 24 ? line : line[..24];
        }
    }

    /// <summary>是否绑定了默认连接。</summary>
    public bool HasBoundConnection => !string.IsNullOrWhiteSpace(Document.ConnectionId);

    /// <summary>更新自定义标题并通知界面。</summary>
    public void SetTitle(string? title)
    {
        Document.Title = title?.Trim() ?? string.Empty;
        OnPropertyChanged(nameof(Title));
    }

    /// <summary>更新默认连接与数据库并通知界面。</summary>
    public void SetConnection(string? connectionId, string? databaseName)
    {
        Document.ConnectionId = string.IsNullOrWhiteSpace(connectionId) ? null : connectionId;
        Document.DatabaseName = string.IsNullOrWhiteSpace(databaseName) ? null : databaseName;
        OnPropertyChanged(nameof(HasBoundConnection));
        OnPropertyChanged(nameof(Title));
    }

    partial void OnSqlTextChanged(string value)
    {
        Document.SqlText = value;
        if (string.IsNullOrWhiteSpace(Document.Title))
        {
            OnPropertyChanged(nameof(Title));
        }
    }
}
