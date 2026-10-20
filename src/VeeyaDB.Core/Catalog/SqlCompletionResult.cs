namespace VeeyaDB.Core;

/// <summary>
/// 补全引擎的输出。
/// </summary>
public sealed class SqlCompletionResult
{
    /// <summary>无建议时的空结果。</summary>
    public static SqlCompletionResult Empty { get; } = new()
    {
        Items = [],
        ReplacementStart = 0,
        ReplacementLength = 0
    };

    /// <summary>建议列表。</summary>
    public required IReadOnlyList<CompletionItem> Items { get; init; }

    /// <summary>应替换的起始下标。</summary>
    public int ReplacementStart { get; init; }

    /// <summary>应替换的长度。</summary>
    public int ReplacementLength { get; init; }

    /// <summary>点号左侧的限定名（表或别名）；非点号上下文为空。</summary>
    public string? MemberOf { get; init; }

    /// <summary>别名解析后的表/视图名；未能解析时与 MemberOf 相同。</summary>
    public string? ResolvedObject { get; init; }
}
