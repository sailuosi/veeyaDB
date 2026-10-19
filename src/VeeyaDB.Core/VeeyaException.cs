namespace VeeyaDB.Core;

/// <summary>
/// 本程序抛出的业务异常。
/// </summary>
public sealed class VeeyaException : Exception
{
    /// <summary>
    /// 创建业务异常。
    /// </summary>
    public VeeyaException(string sourceName, string message, Exception? inner = null)
        : base(message, inner)
    {
        SourceName = sourceName;
    }

    /// <summary>异常来源，例如连接、执行、目录。</summary>
    public string SourceName { get; }
}
