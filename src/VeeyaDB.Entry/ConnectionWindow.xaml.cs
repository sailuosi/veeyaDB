using VeeyaDB.Basis;
using VeeyaDB.Core;

namespace VeeyaDB.Entry;

/// <summary>
/// 新建连接位。
/// </summary>
public partial class ConnectionWindow : Window
{
    /// <summary>用户确认后的连接位。</summary>
    public ConnectionProfile? Profile { get; private set; }

    /// <summary>初始化对话框。</summary>
    public ConnectionWindow()
    {
        InitializeComponent();
    }

    private void Save(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            return;
        }

        var kind = KindBox.SelectedIndex switch
        {
            1 => DatabaseKind.MySql,
            2 => DatabaseKind.PostgreSql,
            3 => DatabaseKind.Sqlite,
            _ => DatabaseKind.SqlServer
        };
        Profile = new ConnectionProfile
        {
            Name = NameBox.Text.Trim(),
            Kind = kind,
            Host = HostBox.Text.Trim(),
            Port = int.TryParse(PortBox.Text, out var port) ? port : 0,
            DatabaseName = DatabaseBox.Text.Trim(),
            FilePath = FileBox.Text.Trim(),
            UserName = UserBox.Text.Trim(),
            Password = PasswordBox.Password,
            IntegratedSecurity = IntegratedBox.IsChecked == true
        };
        DialogResult = true;
    }
}
