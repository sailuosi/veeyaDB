using System.IO;

namespace VeeyaDB.Basis;

/// <summary>
/// 程序目录中的固定路径。
/// </summary>
public static class AppPaths
{
    /// <summary>
    /// 配置库文件。位于程序目录 data/veeya.db。
    /// </summary>
    public static string DatabaseFile =>
        Path.Combine(AppContext.BaseDirectory, "data", "veeya.db");
}
