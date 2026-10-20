using System.Text.RegularExpressions;

namespace VeeyaDB.Core;

/// <summary>
/// 根据光标上下文生成补全列表。不做完整 SQL 语义解析。
/// </summary>
public static partial class SqlCompletionEngine
{
    private static readonly Regex AliasPattern = AliasRegex();

    /// <summary>
    /// 生成补全项。字符串或注释内返回空列表。
    /// </summary>
    public static SqlCompletionResult Complete(SqlCompletionRequest request)
    {
        var text = request.Text ?? string.Empty;
        var caret = Math.Clamp(request.Caret, 0, text.Length);
        if (IsInsideStringOrComment(text, caret))
        {
            return SqlCompletionResult.Empty;
        }

        var prefix = ReadPrefix(text, caret, out var prefixStart, out var memberOf);
        var aliases = BuildAliasMap(CurrentStatement(text, caret));

        if (memberOf is not null)
        {
            var tableName = ResolveAlias(memberOf, aliases) ?? memberOf;
            var columns = FindColumns(request.ColumnsByObject, tableName, request.Objects);
            var items = FilterColumns(columns, prefix);
            return new SqlCompletionResult
            {
                Items = items,
                ReplacementStart = prefixStart,
                ReplacementLength = caret - prefixStart,
                MemberOf = memberOf,
                ResolvedObject = tableName
            };
        }

        var mixed = new List<CompletionItem>();
        foreach (var keyword in SqlKeywordSet.For(request.Kind))
        {
            if (MatchesPrefix(keyword, prefix))
            {
                mixed.Add(new CompletionItem
                {
                    Kind = CompletionItemKind.Keyword,
                    InsertText = keyword,
                    DisplayText = keyword,
                    Description = "关键字"
                });
            }
        }

        foreach (var obj in request.Objects)
        {
            if (!MatchesPrefix(obj.Name, prefix) && !MatchesPrefix(QualifiedName(obj), prefix))
            {
                continue;
            }

            mixed.Add(new CompletionItem
            {
                Kind = obj.Kind == CatalogObjectKind.View ? CompletionItemKind.View : CompletionItemKind.Table,
                InsertText = obj.Name,
                DisplayText = string.IsNullOrEmpty(obj.Schema) ? obj.Name : $"{obj.Schema}.{obj.Name}",
                Description = string.IsNullOrWhiteSpace(obj.Comment)
                    ? (obj.Kind == CatalogObjectKind.View ? "视图" : "表")
                    : obj.Comment
            });
        }

        mixed.Sort(CompareItems);
        return new SqlCompletionResult
        {
            Items = mixed,
            ReplacementStart = prefixStart,
            ReplacementLength = caret - prefixStart
        };
    }

    /// <summary>光标是否落在字符串或注释里。</summary>
    public static bool IsInsideStringOrComment(string text, int caret)
    {
        var i = 0;
        while (i < caret && i < text.Length)
        {
            var ch = text[i];
            if (ch == '-' && Peek(text, i + 1) == '-')
            {
                i = SkipLine(text, i + 2);
                if (i >= caret)
                {
                    return true;
                }

                continue;
            }

            if (ch == '/' && Peek(text, i + 1) == '*')
            {
                var end = SkipBlockComment(text, i + 2, out var closed);
                if (IsCaretInside(i, end, caret, closed))
                {
                    return true;
                }

                i = end;
                continue;
            }

            if (ch == '\'')
            {
                var end = SkipQuoted(text, i + 1, '\'', out var closed);
                if (IsCaretInside(i, end, caret, closed))
                {
                    return true;
                }

                i = end;
                continue;
            }

            if (ch == '"')
            {
                var end = SkipQuoted(text, i + 1, '"', out var closed);
                if (IsCaretInside(i, end, caret, closed))
                {
                    return true;
                }

                i = end;
                continue;
            }

            if (ch == '[')
            {
                var end = SkipBracket(text, i + 1, out var closed);
                if (IsCaretInside(i, end, caret, closed))
                {
                    return true;
                }

                i = end;
                continue;
            }

            if (ch == '$' && TryReadDollarTag(text, i, out var tag, out var contentStart))
            {
                var end = SkipDollar(text, contentStart, tag, out var closed);
                if (IsCaretInside(i, end, caret, closed))
                {
                    return true;
                }

                i = end;
                continue;
            }

            i++;
        }

        return false;
    }

    private static IReadOnlyList<CompletionItem> FilterColumns(IEnumerable<ColumnNode> columns, string prefix)
    {
        var items = columns
            .Where(column => MatchesPrefix(column.Name, prefix))
            .Select(column => new CompletionItem
            {
                Kind = CompletionItemKind.Column,
                InsertText = column.Name,
                DisplayText = column.Name,
                Description = FormatColumnDescription(column)
            })
            .ToList();
        items.Sort(CompareItems);
        return items;
    }

    private static IEnumerable<ColumnNode> FindColumns(
        IReadOnlyDictionary<string, IReadOnlyList<ColumnNode>> map,
        string tableName,
        IReadOnlyList<CatalogObject> objects)
    {
        if (map.TryGetValue(tableName, out var direct))
        {
            return direct;
        }

        var bare = tableName.Contains('.') ? tableName[(tableName.LastIndexOf('.') + 1)..] : tableName;
        if (map.TryGetValue(bare, out var byBare))
        {
            return byBare;
        }

        foreach (var obj in objects)
        {
            if (obj.Name.Equals(bare, StringComparison.OrdinalIgnoreCase)
                || QualifiedName(obj).Equals(tableName, StringComparison.OrdinalIgnoreCase))
            {
                if (map.TryGetValue(obj.Name, out var byObj))
                {
                    return byObj;
                }

                if (map.TryGetValue(QualifiedName(obj), out byObj))
                {
                    return byObj;
                }
            }
        }

        // 未命中具体表时合并全部已缓存列，避免点号后完全空白。
        return map.Values.SelectMany(list => list)
            .GroupBy(column => column.Name, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First());
    }

    private static string? ResolveAlias(string name, IReadOnlyDictionary<string, string> aliases) =>
        aliases.TryGetValue(name, out var table) ? table : null;

    private static Dictionary<string, string> BuildAliasMap(string statement)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in AliasPattern.Matches(statement))
        {
            var table = match.Groups["table"].Value;
            var alias = match.Groups["alias"].Value;
            if (string.IsNullOrWhiteSpace(table) || string.IsNullOrWhiteSpace(alias))
            {
                continue;
            }

            if (IsKeyword(alias))
            {
                continue;
            }

            map[alias] = table;
        }

        return map;
    }

    private static string CurrentStatement(string text, int caret)
    {
        var start = 0;
        for (var i = caret - 1; i >= 0; i--)
        {
            if (text[i] == ';' && !IsInsideStringOrComment(text, i))
            {
                start = i + 1;
                break;
            }
        }

        return text[start..caret];
    }

    private static string ReadPrefix(string text, int caret, out int prefixStart, out string? memberOf)
    {
        memberOf = null;
        var i = caret - 1;
        while (i >= 0 && IsIdentChar(text[i]))
        {
            i--;
        }

        prefixStart = i + 1;
        var prefix = text[prefixStart..caret];

        if (i >= 0 && text[i] == '.')
        {
            var end = i;
            i--;
            while (i >= 0 && IsIdentChar(text[i]))
            {
                i--;
            }

            memberOf = text[(i + 1)..end];
            if (memberOf.Length == 0)
            {
                memberOf = null;
            }
        }

        return prefix;
    }

    private static bool MatchesPrefix(string value, string prefix) =>
        string.IsNullOrEmpty(prefix) || value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);

    private static bool IsIdentChar(char ch) =>
        char.IsLetterOrDigit(ch) || ch == '_' || ch == '@' || ch == '#';

    private static readonly HashSet<string> AliasStopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "JOIN", "INNER", "LEFT", "RIGHT", "FULL", "OUTER", "CROSS", "WHERE", "SET", "ON", "GROUP", "ORDER",
        "HAVING", "LIMIT", "OFFSET", "UNION", "EXCEPT", "INTERSECT", "RETURNING", "INTO", "VALUES"
    };

    private static bool IsKeyword(string value) => AliasStopWords.Contains(value);

    private static string QualifiedName(CatalogObject obj) =>
        string.IsNullOrEmpty(obj.Schema) ? obj.Name : $"{obj.Schema}.{obj.Name}";

    private static string FormatColumnDescription(ColumnNode column)
    {
        if (!string.IsNullOrWhiteSpace(column.Comment) && !string.IsNullOrWhiteSpace(column.DataType))
        {
            return $"{column.DataType}  {column.Comment}";
        }

        if (!string.IsNullOrWhiteSpace(column.Comment))
        {
            return column.Comment;
        }

        if (!string.IsNullOrWhiteSpace(column.DataType))
        {
            return column.DataType;
        }

        return "列";
    }

    private static int CompareItems(CompletionItem left, CompletionItem right)
    {
        var kind = KindOrder(left.Kind).CompareTo(KindOrder(right.Kind));
        return kind != 0
            ? kind
            : string.Compare(left.DisplayText, right.DisplayText, StringComparison.OrdinalIgnoreCase);
    }

    private static int KindOrder(CompletionItemKind kind) => kind switch
    {
        CompletionItemKind.Column => 0,
        CompletionItemKind.Table => 1,
        CompletionItemKind.View => 2,
        CompletionItemKind.Keyword => 3,
        _ => 9
    };

    private static char Peek(string text, int index) =>
        index >= 0 && index < text.Length ? text[index] : '\0';

    private static int SkipLine(string text, int index)
    {
        while (index < text.Length && text[index] != '\n')
        {
            index++;
        }

        return Math.Min(index + 1, text.Length);
    }

    private static bool IsCaretInside(int start, int end, int caret, bool closed) =>
        caret > start && (caret < end || (!closed && caret <= end));

    private static int SkipBlockComment(string text, int index, out bool closed)
    {
        while (index + 1 < text.Length)
        {
            if (text[index] == '*' && text[index + 1] == '/')
            {
                closed = true;
                return index + 2;
            }

            index++;
        }

        closed = false;
        return text.Length;
    }

    private static int SkipQuoted(string text, int index, char quote, out bool closed)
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

                closed = true;
                return index + 1;
            }

            index++;
        }

        closed = false;
        return text.Length;
    }

    private static int SkipBracket(string text, int index, out bool closed)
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

                closed = true;
                return index + 1;
            }

            index++;
        }

        closed = false;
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

    private static int SkipDollar(string text, int index, string tag, out bool closed)
    {
        var found = text.IndexOf(tag, index, StringComparison.Ordinal);
        if (found < 0)
        {
            closed = false;
            return text.Length;
        }

        closed = true;
        return found + tag.Length;
    }

    [GeneratedRegex(
        @"\b(?:FROM|JOIN)\s+(?<table>[\[\]""`]?[\w\.]+[\[\]""`]?)(?:\s+(?:AS\s+)?(?<alias>[\[\]""`]?\w+[\[\]""`]?))?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AliasRegex();
}
