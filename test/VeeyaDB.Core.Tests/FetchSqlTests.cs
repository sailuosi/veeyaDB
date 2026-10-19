using VeeyaDB.Basis;
using VeeyaDB.Core;

namespace VeeyaDB.Core.Tests;

public class FetchSqlTests
{
    [Fact]
    public void Page_wraps_sql_server_select()
    {
        var sql = FetchSql.Apply("SELECT * FROM t", DatabaseKind.SqlServer, ResultFetchMode.Page, 2, 10, 100, out var rewritten);
        Assert.True(rewritten);
        Assert.Contains("OFFSET 10 ROWS FETCH NEXT 10 ROWS ONLY", sql);
    }

    [Fact]
    public void All_does_not_rewrite()
    {
        var sql = FetchSql.Apply("SELECT * FROM t", DatabaseKind.MySql, ResultFetchMode.All, 1, 10, 100, out var rewritten);
        Assert.False(rewritten);
        Assert.Equal("SELECT * FROM t", sql);
    }
}
