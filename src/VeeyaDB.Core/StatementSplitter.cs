namespace VeeyaDB.Core;

/// <summary>
/// 把脚本文本切成可逐条执行的语句。
/// </summary>
public static class StatementSplitter
{
    /// <summary>
    /// 按分号和独立 GO 行切分。字符串、注释、括号标识符和美元引号中的分号不切分。
    /// </summary>
    public static IReadOnlyList<ScriptStatement> Split(string text)
    {
        var result = new List<ScriptStatement>();
        if (string.IsNullOrEmpty(text))
        {
            return result;
        }

        var start = 0;
        var i = 0;
        while (i < text.Length)
        {
            if (AtLineStart(text, i) && TryReadGo(text, i, out var next))
            {
                Add(result, text, start, i);
                i = next;
                start = i;
                continue;
            }

            var ch = text[i];
            if (ch == '-' && Peek(text, i + 1) == '-')
            {
                i = SkipLine(text, i + 2);
                continue;
            }

            if (ch == '/' && Peek(text, i + 1) == '*')
            {
                i = SkipBlockComment(text, i + 2);
                continue;
            }

            if (ch == '\'')
            {
                i = SkipQuoted(text, i + 1, '\'');
                continue;
            }

            if (ch == '"')
            {
                i = SkipQuoted(text, i + 1, '"');
                continue;
            }

            if (ch == '[')
            {
                i = SkipBracket(text, i + 1);
                continue;
            }

            if (ch == '$' && TryReadDollarTag(text, i, out var tag, out var contentStart))
            {
                i = SkipDollar(text, contentStart, tag);
                continue;
            }

            if (ch == ';')
            {
                Add(result, text, start, i);
                i++;
                start = i;
                continue;
            }

            i++;
        }

        Add(result, text, start, text.Length);
        return result;
    }

    private static void Add(List<ScriptStatement> result, string text, int start, int end)
    {
        var slice = text[start..end];
        if (string.IsNullOrWhiteSpace(slice))
        {
            return;
        }

        result.Add(new ScriptStatement { Text = slice.Trim(), Start = start });
    }

    private static bool AtLineStart(string text, int index)
    {
        var i = index - 1;
        while (i >= 0 && (text[i] == ' ' || text[i] == '\t'))
        {
            i--;
        }

        return i < 0 || text[i] == '\n' || text[i] == '\r';
    }

    private static bool TryReadGo(string text, int index, out int next)
    {
        next = index;
        if (index + 2 > text.Length)
        {
            return false;
        }

        if (!text.AsSpan(index, 2).Equals("GO", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var i = index + 2;
        if (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '_'))
        {
            return false;
        }

        while (i < text.Length && (text[i] == ' ' || text[i] == '\t'))
        {
            i++;
        }

        if (i < text.Length && text[i] != '\r' && text[i] != '\n')
        {
            return false;
        }

        if (i < text.Length && text[i] == '\r')
        {
            i++;
        }

        if (i < text.Length && text[i] == '\n')
        {
            i++;
        }

        next = i;
        return true;
    }

    private static int SkipLine(string text, int index)
    {
        while (index < text.Length && text[index] != '\n')
        {
            index++;
        }

        return Math.Min(index + 1, text.Length);
    }

    private static int SkipBlockComment(string text, int index)
    {
        while (index + 1 < text.Length)
        {
            if (text[index] == '*' && text[index + 1] == '/')
            {
                return index + 2;
            }

            index++;
        }

        return text.Length;
    }

    private static int SkipQuoted(string text, int index, char quote)
    {
        while (index < text.Length)
        {
            if (text[index] == quote)
            {
                if (Peek(text, index + 1) == quote)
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
                if (Peek(text, index + 1) == ']')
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

    private static bool TryReadDollarTag(string text, int index, out string tag, out int contentStart)
    {
        tag = string.Empty;
        contentStart = index;
        var i = index + 1;
        while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '_'))
        {
            i++;
        }

        if (i >= text.Length || text[i] != '$')
        {
            return false;
        }

        tag = text[index..(i + 1)];
        contentStart = i + 1;
        return true;
    }

    private static int SkipDollar(string text, int index, string tag)
    {
        var found = text.IndexOf(tag, index, StringComparison.Ordinal);
        return found < 0 ? text.Length : found + tag.Length;
    }

    private static char Peek(string text, int index) =>
        index >= 0 && index < text.Length ? text[index] : '\0';
}
