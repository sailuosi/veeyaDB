namespace VeeyaDB.Core;

/// <summary>
/// 执行前闸门的结论。
/// </summary>
public enum GateDecision
{
    /// <summary>可以发送。</summary>
    Allow,

    /// <summary>只读连接拒绝了写入。</summary>
    RejectReadOnly,

    /// <summary>拒绝没有 WHERE 的 UPDATE 或 DELETE。</summary>
    RejectUnconditionalWrite
}

/// <summary>
/// 只读连接和无条件写入的执行闸门。
/// </summary>
public static class SqlGate
{
    /// <summary>
    /// 判断一条已经切分好的语句能否执行。
    /// </summary>
    public static GateDecision Evaluate(string statement, bool readOnly, bool allowUnconditionalWrite)
    {
        var words = ReadWords(statement);
        if (words.Count == 0)
        {
            return GateDecision.Allow;
        }

        if (readOnly && !IsQuery(words))
        {
            return GateDecision.RejectReadOnly;
        }

        if (!allowUnconditionalWrite && IsUnconditionalWrite(words))
        {
            return GateDecision.RejectUnconditionalWrite;
        }

        return GateDecision.Allow;
    }

    private static bool IsQuery(IReadOnlyList<Word> words)
    {
        var first = words[0].Text;
        return first.Equals("SELECT", StringComparison.OrdinalIgnoreCase)
            || first.Equals("WITH", StringComparison.OrdinalIgnoreCase)
            || first.Equals("EXPLAIN", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsUnconditionalWrite(IReadOnlyList<Word> words)
    {
        var verb = FindWriteVerb(words);
        if (verb < 0)
        {
            return false;
        }

        for (var i = verb + 1; i < words.Count; i++)
        {
            if (words[i].Depth == words[verb].Depth
                && words[i].Text.Equals("WHERE", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private static int FindWriteVerb(IReadOnlyList<Word> words)
    {
        for (var i = 0; i < words.Count; i++)
        {
            if (words[i].Depth != 0)
            {
                continue;
            }

            var text = words[i].Text;
            if (text.Equals("UPDATE", StringComparison.OrdinalIgnoreCase)
                || text.Equals("DELETE", StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private static List<Word> ReadWords(string statement)
    {
        var words = new List<Word>();
        var depth = 0;
        var i = 0;
        while (i < statement.Length)
        {
            var ch = statement[i];
            if (char.IsWhiteSpace(ch))
            {
                i++;
                continue;
            }

            if (ch == '-' && i + 1 < statement.Length && statement[i + 1] == '-')
            {
                while (i < statement.Length && statement[i] != '\n')
                {
                    i++;
                }

                continue;
            }

            if (ch == '/' && i + 1 < statement.Length && statement[i + 1] == '*')
            {
                i += 2;
                while (i + 1 < statement.Length && !(statement[i] == '*' && statement[i + 1] == '/'))
                {
                    i++;
                }

                i = Math.Min(i + 2, statement.Length);
                continue;
            }

            if (ch == '\'')
            {
                i = SkipQuote(statement, i + 1, '\'');
                continue;
            }

            if (ch == '"')
            {
                i = SkipQuote(statement, i + 1, '"');
                continue;
            }

            if (ch == '[')
            {
                i = SkipBracket(statement, i + 1);
                continue;
            }

            if (ch == '(')
            {
                depth++;
                i++;
                continue;
            }

            if (ch == ')')
            {
                depth = Math.Max(0, depth - 1);
                i++;
                continue;
            }

            if (char.IsLetter(ch) || ch == '_')
            {
                var start = i;
                i++;
                while (i < statement.Length && (char.IsLetterOrDigit(statement[i]) || statement[i] == '_'))
                {
                    i++;
                }

                words.Add(new Word(statement[start..i], depth));
                continue;
            }

            i++;
        }

        return words;
    }

    private static int SkipQuote(string text, int index, char quote)
    {
        while (index < text.Length)
        {
            if (text[index] == quote)
            {
                if (index + 1 < text.Length && text[index + 1] == quote)
                {
                    index += 2;
                    continue;
                }

                return index + 1;
            }

            index++;
        }

        return text.Length;
    }

    private static int SkipBracket(string text, int index)
    {
        while (index < text.Length)
        {
            if (text[index] == ']')
            {
                return index + 1;
            }

            index++;
        }

        return text.Length;
    }

    private readonly record struct Word(string Text, int Depth);
}
