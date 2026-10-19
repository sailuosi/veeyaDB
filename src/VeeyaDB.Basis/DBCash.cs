using System.Collections.Concurrent;
using System.IO;
using System.Reflection;
using mooSQL.data;

namespace VeeyaDB.Basis;

/// <summary>
/// 全局连接位入口。0 号位是软件自己的配置库，100 起是用户配置的数据库。
/// </summary>
public static class DBCash
{
    /// <summary>配置库连接位。</summary>
    public const int ConfigPosition = 0;

    /// <summary>动态连接位的起始编号。</summary>
    public const int DynamicStart = 100;

    private static DBInsCash? _cash;

    /// <summary>把配置库挂到 0 号位。重复调用会换掉该位上的库。</summary>
    public static void MountConfig(string sqliteFile)
    {
        var directory = Path.GetDirectoryName(sqliteFile);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var config = new DataBase
        {
            name = "veeya",
            dbType = DataBaseType.SQLite,
            DBConnectStr = "Data Source=" + sqliteFile,
            databaseName = sqliteFile,
            writable = true
        };
        Mount(ConfigPosition, config);
    }

    /// <summary>登记一个连接位。已有实例会被换掉。</summary>
    public static void Mount(int position, DataBase config)
    {
        if (position != ConfigPosition && position < DynamicStart)
        {
            throw new InvalidOperationException("动态连接位从 100 开始。");
        }

        config.index = position;
        var cash = Ensure();
        cash.addDataBase(position, config);
        Forget(position);
    }

    /// <summary>取得连接位上的数据库实例。</summary>
    public static DBInstance Get(int position) => Ensure().getInstance(position);

    /// <summary>取得连接位上的 SQL 构造器。</summary>
    public static SQLBuilder useSQL(int position) => Get(position).useSQL();

    private static DBInsCash Ensure()
    {
        if (_cash is null)
        {
            _cash = new DBInsCash
            {
                dialectFactory = new DialectFactory()
            };
        }

        return _cash;
    }

    private static void Forget(int position)
    {
        if (_cash is null)
        {
            return;
        }

        var map = typeof(DBInsCash)
            .GetField("dbMap", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.GetValue(_cash) as ConcurrentDictionary<int, DBInstance>;
        map?.TryRemove(position, out _);
    }
}
