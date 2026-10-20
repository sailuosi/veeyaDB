using VeeyaDB.Basis;
using VeeyaDB.Core;

namespace VeeyaDB.Core.Tests;

public class SqlKeywordSetTests
{
    [Theory]
    [InlineData(DatabaseKind.SqlServer, "TOP")]
    [InlineData(DatabaseKind.MySql, "LIMIT")]
    [InlineData(DatabaseKind.PostgreSql, "RETURNING")]
    [InlineData(DatabaseKind.Sqlite, "AUTOINCREMENT")]
    public void Includes_dialect_keywords(DatabaseKind kind, string expected)
    {
        var words = SqlKeywordSet.For(kind);
        Assert.Contains(expected, words, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("SELECT", words, StringComparer.OrdinalIgnoreCase);
    }
}
