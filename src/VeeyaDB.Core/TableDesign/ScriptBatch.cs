using System.Text;

namespace VeeyaDB.Core;

/// <summary>
/// 有序 DDL 批次，保存前展示给用户确认。
/// </summary>
public sealed class ScriptBatch
{
    /// <summary>按执行顺序排列的语句。</summary>
    public IReadOnlyList<DdlStatement> Statements { get; init; } = [];

    /// <summary>是否没有任何变更。</summary>
    public bool IsEmpty => Statements.Count == 0;

    /// <summary>带意图注释的完整脚本文本。</summary>
    public string CombinedText
    {
        get
        {
            var builder = new StringBuilder();
            foreach (var statement in Statements)
            {
                if (builder.Length > 0)
                {
                    builder.AppendLine().AppendLine();
                }

                builder.Append("-- ").AppendLine(statement.Intent);
                builder.Append(statement.Sql.Trim());
            }

            return builder.ToString();
        }
    }
}
