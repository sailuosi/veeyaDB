using VeeyaDB.Basis;
using VeeyaDB.Core;
using VeeyaDB.Entry.ViewModels;

namespace VeeyaDB.Entry;

/// <summary>
/// 程序入口。在这里组装配置库和主窗口。
/// </summary>
public partial class App : Application
{
    private AppStore? _store;

    /// <inheritdoc />
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _store = new AppStore(AppPaths.DatabaseFile);
        _store.Initialize();
        var window = new MainWindow(new MainViewModel(_store));
        MainWindow = window;
        window.Show();
    }

    /// <inheritdoc />
    protected override void OnExit(ExitEventArgs e)
    {
        _store?.Dispose();
        base.OnExit(e);
    }
}
