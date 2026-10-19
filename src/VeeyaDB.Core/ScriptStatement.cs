namespace VeeyaDB.Core;

/// <summary>
/// 切分后的一条语句。
/// </summary>
public sealed class ScriptStatement
{
    /// <summary>语句文本，不含批次分隔符 GO。</summary>
    public required string Text { get; init; }

    /// <summary>在原始脚本中的起始位置。</summary>
    public int Start { get; init; }
}
