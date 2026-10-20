namespace VeeyaDB.Core;

/// <summary>
/// DDL 批次执行结果。失败时不回滚已执行语句。
/// </summary>
public sealed class DdlBatchResult
{
    /// <summary>已成功执行的语句条数。</summary>
    public int ExecutedCount { get; init; }

    /// <summary>失败语句的 SQL；全部成功时为空。</summary>
    public string? FailedSql { get; init; }

    /// <summary>失败原因。</summary>
    public string? ErrorMessage { get; init; }

    /// <summary>是否全部成功。</summary>
    public bool Succeeded => string.IsNullOrEmpty(FailedSql) && string.IsNullOrEmpty(ErrorMessage);
}
