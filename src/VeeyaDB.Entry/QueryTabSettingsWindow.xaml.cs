using VeeyaDB.Basis;
using VeeyaDB.Core;

namespace VeeyaDB.Entry;

/// <summary>
/// 查询页签属性：名称、默认连接与数据库。
/// </summary>
public partial class QueryTabSettingsWindow : HandyControl.Controls.Window
{
    private readonly IReadOnlyList<ConnectionProfile> _connections;
    private readonly Func<ConnectionProfile, Task<IReadOnlyList<string>>> _listDatabases;

    /// <summary>确认后的标题。</summary>
    public string TitleText { get; private set; } = string.Empty;

    /// <summary>确认后的连接 Id。空表示跟随左侧树。</summary>
    public string? ConnectionId { get; private set; }

    /// <summary>确认后的数据库名。</summary>
    public string? DatabaseName { get; private set; }

    /// <summary>创建页签设置窗口。</summary>
    public QueryTabSettingsWindow(
        string currentTitle,
        string? connectionId,
        string? databaseName,
        IReadOnlyList<ConnectionProfile> connections,
        Func<ConnectionProfile, Task<IReadOnlyList<string>>> listDatabases)
    {
        _connections = connections;
        _listDatabases = listDatabases;
        InitializeComponent();
        TitleBox.Text = currentTitle;

        var follow = new ConnectionChoice(null, "（跟随左侧树选中）");
        var items = new List<ConnectionChoice> { follow };
        items.AddRange(connections.Select(profile => new ConnectionChoice(profile.Id, profile.Name)));
        ConnectionBox.ItemsSource = items;
        ConnectionBox.SelectedItem = items.FirstOrDefault(item => item.Id == connectionId) ?? follow;
        DatabaseBox.Text = databaseName ?? string.Empty;
        _ = RefreshDatabasesAsync();
    }

    private async void OnConnectionChanged(object sender, SelectionChangedEventArgs e)
    {
        await RefreshDatabasesAsync();
    }

    private async Task RefreshDatabasesAsync()
    {
        var previous = DatabaseBox.Text;
        DatabaseBox.ItemsSource = null;
        if (ConnectionBox.SelectedItem is not ConnectionChoice { Id: { Length: > 0 } id })
        {
            DatabaseBox.IsEnabled = false;
            DatabaseBox.Text = string.Empty;
            return;
        }

        DatabaseBox.IsEnabled = true;
        var profile = _connections.FirstOrDefault(item => item.Id == id);
        if (profile is null)
        {
            return;
        }

        if (profile.Kind == DatabaseKind.Sqlite)
        {
            DatabaseBox.ItemsSource = Array.Empty<string>();
            DatabaseBox.Text = string.Empty;
            DatabaseBox.IsEnabled = false;
            return;
        }

        try
        {
            var names = await _listDatabases(profile);
            DatabaseBox.ItemsSource = names;
            if (!string.IsNullOrWhiteSpace(previous)
                && names.Any(name => name.Equals(previous, StringComparison.OrdinalIgnoreCase)))
            {
                DatabaseBox.Text = previous;
            }
            else if (string.IsNullOrWhiteSpace(previous)
                     && !string.IsNullOrWhiteSpace(profile.LastDatabase))
            {
                DatabaseBox.Text = profile.LastDatabase;
            }
            else if (string.IsNullOrWhiteSpace(previous)
                     && !string.IsNullOrWhiteSpace(profile.DatabaseName))
            {
                DatabaseBox.Text = profile.DatabaseName;
            }
            else
            {
                DatabaseBox.Text = previous;
            }
        }
        catch
        {
            DatabaseBox.ItemsSource = Array.Empty<string>();
            DatabaseBox.Text = previous;
        }
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        TitleText = TitleBox.Text.Trim();
        ConnectionId = ConnectionBox.SelectedItem is ConnectionChoice { Id: { Length: > 0 } id } ? id : null;
        DatabaseName = ConnectionId is null || string.IsNullOrWhiteSpace(DatabaseBox.Text)
            ? null
            : DatabaseBox.Text.Trim();
        DialogResult = true;
    }

    private sealed record ConnectionChoice(string? Id, string Name);
}
