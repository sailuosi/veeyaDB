using System.IO;
using System.Text;
using System.Xml;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;
using VeeyaDB.Basis;
using VeeyaDB.Core;

namespace VeeyaDB.Entry.Editor;

/// <summary>
/// 按方言加载 AvalonEdit SQL 语法高亮。关键字与补全共用 SqlKeywordSet。
/// </summary>
public static class SqlHighlighting
{
    private static readonly object Gate = new();
    private static readonly Dictionary<DatabaseKind, IHighlightingDefinition> Cache = [];

    /// <summary>返回指定方言的高亮定义；无连接时用 SQL Server 规则。</summary>
    public static IHighlightingDefinition For(DatabaseKind? kind)
    {
        var key = kind ?? DatabaseKind.SqlServer;
        lock (Gate)
        {
            if (Cache.TryGetValue(key, out var cached))
            {
                return cached;
            }

            var definition = Load(key);
            Cache[key] = definition;
            return definition;
        }
    }

    private static IHighlightingDefinition Load(DatabaseKind kind)
    {
        var xml = BuildXshd(kind);
        using var reader = XmlReader.Create(new StringReader(xml));
        return HighlightingLoader.Load(reader, HighlightingManager.Instance);
    }

    private static string BuildXshd(DatabaseKind kind)
    {
        var name = kind switch
        {
            DatabaseKind.MySql => "VeeyaSQL-MySql",
            DatabaseKind.PostgreSql => "VeeyaSQL-PostgreSql",
            DatabaseKind.Sqlite => "VeeyaSQL-Sqlite",
            _ => "VeeyaSQL-SqlServer"
        };

        var builder = new StringBuilder();
        builder.AppendLine("""<?xml version="1.0" encoding="utf-8"?>""");
        builder.Append("<SyntaxDefinition name=\"").Append(name)
            .AppendLine("\" xmlns=\"http://icsharpcode.net/sharpdevelop/syntaxdefinition/2008\">");
        // 浅色编辑器配色：关键字蓝、注释绿、字符串褐、数字青绿。
        builder.AppendLine("""  <Color name="Comment" foreground="#008000" />""");
        builder.AppendLine("""  <Color name="String" foreground="#A31515" />""");
        builder.AppendLine("""  <Color name="Number" foreground="#098658" />""");
        builder.AppendLine("""  <Color name="Keyword" foreground="#0000FF" fontWeight="bold" />""");
        builder.AppendLine("""  <RuleSet ignoreCase="true">""");
        builder.AppendLine("""    <Span color="Comment" begin="--" />""");
        builder.AppendLine("""    <Span color="Comment" multiline="true" begin="/\*" end="\*/" />""");

        // 方言特有字面量写在通用引号之前，优先匹配。
        if (kind == DatabaseKind.SqlServer)
        {
            builder.AppendLine("""    <Span color="String" begin="N'" end="'" />""");
            builder.AppendLine("""    <Span color="String" multiline="true" begin="\[" end="\]" />""");
        }

        if (kind == DatabaseKind.PostgreSql)
        {
            // 简化美元引号：成对 $$；带标签的形式允许不完美。
            builder.AppendLine("""    <Span color="String" multiline="true" begin="\$\$" end="\$\$" />""");
        }

        if (kind == DatabaseKind.MySql)
        {
            builder.AppendLine("""    <Span color="String" multiline="true" begin="`" end="`" />""");
        }

        builder.AppendLine("""    <Span color="String" multiline="true" begin="'" end="'" />""");
        builder.AppendLine("""    <Span color="String" multiline="true" begin="&quot;" end="&quot;" />""");

        builder.AppendLine("""    <Keywords color="Keyword">""");
        foreach (var word in SqlKeywordSet.For(kind))
        {
            builder.Append("      <Word>").Append(XmlEscape(word)).AppendLine("</Word>");
        }

        builder.AppendLine("""    </Keywords>""");
        builder.AppendLine("""    <Rule color="Number">\b0[xX][0-9a-fA-F]+\b</Rule>""");
        builder.AppendLine("""    <Rule color="Number">\b\d+(\.\d+)?([eE][+-]?\d+)?\b</Rule>""");
        builder.AppendLine("""  </RuleSet>""");
        builder.AppendLine("</SyntaxDefinition>");
        return builder.ToString();
    }

    private static string XmlEscape(string value) =>
        value.Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal);
}
