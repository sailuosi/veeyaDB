using VeeyaDB.Basis;
using VeeyaDB.Core;

namespace VeeyaDB.Core.Tests;

public class StatementSplitterTests
{
    [Fact]
    public void Split_keeps_semicolon_inside_string()
    {
        var parts = StatementSplitter.Split("SELECT ';'; SELECT 2");
        Assert.Equal(2, parts.Count);
        Assert.Equal("SELECT ';'", parts[0].Text);
    }

    [Fact]
    public void Split_treats_go_as_batch_separator()
    {
        var parts = StatementSplitter.Split("SELECT 1\nGO\nSELECT 2");
        Assert.Equal(["SELECT 1", "SELECT 2"], parts.Select(item => item.Text).ToArray());
    }

    [Fact]
    public void Split_keeps_dollar_quote()
    {
        var parts = StatementSplitter.Split("SELECT $tag$ a; b $tag$; SELECT 2");
        Assert.Equal(2, parts.Count);
        Assert.Contains("$tag$", parts[0].Text);
    }
}
