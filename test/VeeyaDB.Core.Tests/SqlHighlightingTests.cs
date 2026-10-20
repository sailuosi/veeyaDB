using VeeyaDB.Basis;
using VeeyaDB.Entry.Editor;

namespace VeeyaDB.Core.Tests;

public class SqlHighlightingTests
{
    [Theory]
    [InlineData(DatabaseKind.SqlServer)]
    [InlineData(DatabaseKind.MySql)]
    [InlineData(DatabaseKind.PostgreSql)]
    [InlineData(DatabaseKind.Sqlite)]
    public void Loads_dialect_definition(DatabaseKind kind)
    {
        var definition = SqlHighlighting.For(kind);
        Assert.NotNull(definition);
        Assert.False(string.IsNullOrWhiteSpace(definition.Name));
        Assert.NotNull(definition.MainRuleSet);
    }
}
