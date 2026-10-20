using System.IO;
using Microsoft.Win32;
using VeeyaDB.Basis;
using VeeyaDB.Core;

namespace VeeyaDB.Entry;

/// <summary>
/// 新建或编辑连接：先选类型，再填该类型的配置表单。
/// </summary>
public partial class ConnectionWindow : HandyControl.Controls.Window
{
    private DatabaseKind _kind;
    private readonly ConnectionProfile? _existing;
    private readonly bool _isEdit;

    /// <summary>用户确认后的连接位。</summary>
    public ConnectionProfile? Profile { get; private set; }

    /// <summary>新建连接。</summary>
    public ConnectionWindow()
    {
        InitializeComponent();
    }

    /// <summary>编辑已有连接。</summary>
    public ConnectionWindow(ConnectionProfile existing)
    {
        ArgumentNullException.ThrowIfNull(existing);
        _existing = existing;
        _isEdit = true;
        InitializeComponent();
        Title = "编辑连接";
        Loaded += (_, _) => EnterForm(existing.Kind, loadExisting: true);
    }

    private void PickSqlServer(object sender, RoutedEventArgs e) => EnterForm(DatabaseKind.SqlServer);

    private void PickMySql(object sender, RoutedEventArgs e) => EnterForm(DatabaseKind.MySql);

    private void PickPostgreSql(object sender, RoutedEventArgs e) => EnterForm(DatabaseKind.PostgreSql);

    private void PickSqlite(object sender, RoutedEventArgs e) => EnterForm(DatabaseKind.Sqlite);

    private void BackToKind(object sender, RoutedEventArgs e)
    {
        if (_isEdit)
        {
            return;
        }

        KindStep.Visibility = Visibility.Visible;
        FormStep.Visibility = Visibility.Collapsed;
        TestButton.Visibility = Visibility.Collapsed;
        SaveButton.Visibility = Visibility.Collapsed;
        StatusText.Text = string.Empty;
    }

    private void EnterForm(DatabaseKind kind, bool loadExisting = false)
    {
        _kind = kind;
        KindStep.Visibility = Visibility.Collapsed;
        FormStep.Visibility = Visibility.Visible;
        TestButton.Visibility = Visibility.Visible;
        SaveButton.Visibility = Visibility.Visible;
        KindTitle.Text = ConnectionDefaults.DisplayName(kind);
        KindIcon.Content = new object();
        KindIcon.ContentTemplate = kind switch
        {
            DatabaseKind.SqlServer => (DataTemplate)FindResource("SqlServerIcon"),
            DatabaseKind.MySql => (DataTemplate)FindResource("MySqlIcon"),
            DatabaseKind.PostgreSql => (DataTemplate)FindResource("PostgreSqlIcon"),
            DatabaseKind.Sqlite => (DataTemplate)FindResource("SqliteIcon"),
            _ => (DataTemplate)FindResource("DatabaseIcon")
        };

        // 编辑时不允许改类型，隐藏「更改类型」。
        ChangeKindButton.Visibility = _isEdit ? Visibility.Collapsed : Visibility.Visible;

        if (loadExisting && _existing is not null)
        {
            LoadExisting(_existing);
        }
        else
        {
            ApplyKindDefaults();
        }

        ApplyFieldVisibility();
        StatusText.Text = string.Empty;
        NameBox.Focus();
    }

    private void LoadExisting(ConnectionProfile profile)
    {
        NameBox.Text = profile.Name;
        HostBox.Text = string.IsNullOrWhiteSpace(profile.Host) ? "localhost" : profile.Host;
        PortBox.Text = profile.Port > 0
            ? profile.Port.ToString()
            : (ConnectionDefaults.DefaultPort(profile.Kind) > 0
                ? ConnectionDefaults.DefaultPort(profile.Kind).ToString()
                : string.Empty);
        DatabaseBox.Text = profile.DatabaseName;
        FileBox.Text = profile.FilePath;
        UserBox.Text = profile.UserName;
        PasswordBox.Password = profile.Password;
        IntegratedBox.IsChecked = profile.IntegratedSecurity;
        ReadOnlyBox.IsChecked = profile.IsReadOnly;
        ApplyIntegratedState();
    }

    private void ApplyKindDefaults()
    {
        NameBox.Text = string.Empty;
        HostBox.Text = "localhost";
        PortBox.Text = ConnectionDefaults.DefaultPort(_kind) > 0
            ? ConnectionDefaults.DefaultPort(_kind).ToString()
            : string.Empty;
        DatabaseBox.Text = ConnectionDefaults.DefaultDatabase(_kind);
        FileBox.Text = string.Empty;
        UserBox.Text = ConnectionDefaults.DefaultUser(_kind);
        PasswordBox.Password = string.Empty;
        IntegratedBox.IsChecked = false;
        ReadOnlyBox.IsChecked = false;
        ApplyIntegratedState();
    }

    private void ApplyFieldVisibility()
    {
        var server = _kind != DatabaseKind.Sqlite;
        var sqlServer = _kind == DatabaseKind.SqlServer;

        SetRow(HostLabel, HostBox, server);
        SetRow(PortLabel, PortBox, server);
        SetRow(DatabaseLabel, DatabaseBox, server);
        SetRow(FileLabel, FileRow, !server);
        SetRow(UserLabel, UserBox, server);
        SetRow(PasswordLabel, PasswordBox, server);
        IntegratedBox.Visibility = sqlServer ? Visibility.Visible : Visibility.Collapsed;
    }

    private static void SetRow(UIElement label, UIElement field, bool visible)
    {
        var visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        label.Visibility = visibility;
        field.Visibility = visibility;
    }

    private void IntegratedChanged(object sender, RoutedEventArgs e) => ApplyIntegratedState();

    private void ApplyIntegratedState()
    {
        var integrated = _kind == DatabaseKind.SqlServer && IntegratedBox.IsChecked == true;
        UserBox.IsEnabled = !integrated;
        PasswordBox.IsEnabled = !integrated;
        if (integrated)
        {
            UserBox.Text = string.Empty;
            PasswordBox.Password = string.Empty;
        }
    }

    private void BrowseFile(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "SQLite 数据库|*.db;*.sqlite;*.sqlite3|所有文件|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) == true)
        {
            FileBox.Text = dialog.FileName;
        }
    }

    private void CreateFile(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "SQLite 数据库|*.db;*.sqlite;*.sqlite3|所有文件|*.*",
            AddExtension = true,
            DefaultExt = ".db",
            FileName = "data.db"
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            var path = dialog.FileName;
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            if (!File.Exists(path))
            {
                File.WriteAllBytes(path, []);
            }

            FileBox.Text = path;
            StatusText.Foreground = System.Windows.Media.Brushes.DarkGreen;
            StatusText.Text = "已创建空库文件。";
        }
        catch (Exception ex)
        {
            StatusText.Foreground = System.Windows.Media.Brushes.DarkRed;
            StatusText.Text = ex.Message;
        }
    }

    private async void TestConnection(object sender, RoutedEventArgs e)
    {
        if (!TryBuildProfile(out var profile, out var error))
        {
            StatusText.Foreground = System.Windows.Media.Brushes.DarkRed;
            StatusText.Text = error;
            return;
        }

        TestButton.IsEnabled = false;
        SaveButton.IsEnabled = false;
        ChangeKindButton.IsEnabled = false;
        StatusText.Foreground = System.Windows.Media.Brushes.DimGray;
        StatusText.Text = "正在测试连接…";
        // 让「正在测试」先画出来，再进后台试连（mooSQL 会在调用线程同步 Open）。
        await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
        try
        {
            var result = await ConnectionTester.TryAsync(profile, CancellationToken.None).ConfigureAwait(true);
            StatusText.Foreground = result.Succeeded
                ? System.Windows.Media.Brushes.DarkGreen
                : System.Windows.Media.Brushes.DarkRed;
            StatusText.Text = result.Message;
        }
        finally
        {
            TestButton.IsEnabled = true;
            SaveButton.IsEnabled = true;
            ChangeKindButton.IsEnabled = true;
        }
    }

    private void Save(object sender, RoutedEventArgs e)
    {
        if (!TryBuildProfile(out var profile, out var error))
        {
            StatusText.Foreground = System.Windows.Media.Brushes.DarkRed;
            StatusText.Text = error;
            return;
        }

        Profile = profile;
        DialogResult = true;
    }

    private bool TryBuildProfile(out ConnectionProfile profile, out string error)
    {
        profile = _existing is null
            ? new ConnectionProfile { Kind = _kind }
            : new ConnectionProfile
            {
                Id = _existing.Id,
                Slot = _existing.Slot,
                Kind = _kind,
                GroupName = _existing.GroupName,
                LastDatabase = _existing.LastDatabase
            };
        error = string.Empty;

        if (_kind == DatabaseKind.Sqlite)
        {
            if (string.IsNullOrWhiteSpace(FileBox.Text))
            {
                error = "请填写或选择 SQLite 文件路径。";
                return false;
            }

            profile.FilePath = FileBox.Text.Trim();
        }
        else
        {
            if (string.IsNullOrWhiteSpace(HostBox.Text))
            {
                error = "请填写主机。";
                return false;
            }

            if (!int.TryParse(PortBox.Text.Trim(), out var port) || port <= 0)
            {
                error = "请填写有效端口。";
                return false;
            }

            profile.Host = HostBox.Text.Trim();
            profile.Port = port;
            profile.DatabaseName = DatabaseBox.Text.Trim();
            profile.UserName = UserBox.Text.Trim();
            profile.Password = PasswordBox.Password;
            profile.IntegratedSecurity = _kind == DatabaseKind.SqlServer && IntegratedBox.IsChecked == true;
        }

        profile.IsReadOnly = ReadOnlyBox.IsChecked == true;
        profile.Name = string.IsNullOrWhiteSpace(NameBox.Text)
            ? ConnectionDefaults.SuggestName(profile)
            : NameBox.Text.Trim();
        return true;
    }
}
