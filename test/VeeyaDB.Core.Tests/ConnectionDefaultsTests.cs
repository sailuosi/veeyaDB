using VeeyaDB.Basis;
using VeeyaDB.Core;

namespace VeeyaDB.Core.Tests;

public class ConnectionDefaultsTests
{
    [Theory]
    [InlineData(DatabaseKind.SqlServer, 1433)]
    [InlineData(DatabaseKind.MySql, 3306)]
    [InlineData(DatabaseKind.PostgreSql, 5432)]
    [InlineData(DatabaseKind.Sqlite, 0)]
    public void Default_ports(DatabaseKind kind, int expected)
    {
        Assert.Equal(expected, ConnectionDefaults.DefaultPort(kind));
        Assert.Equal(expected, ConnectionDefaults.ResolvePort(kind, 0));
        Assert.Equal(9999, ConnectionDefaults.ResolvePort(kind, 9999));
    }

    [Fact]
    public void Suggests_name_from_host_or_file()
    {
        Assert.Equal(
            "PostgreSQL localhost",
            ConnectionDefaults.SuggestName(new ConnectionProfile
            {
                Kind = DatabaseKind.PostgreSql,
                Host = "localhost"
            }));

        Assert.Equal(
            "SQLite demo",
            ConnectionDefaults.SuggestName(new ConnectionProfile
            {
                Kind = DatabaseKind.Sqlite,
                FilePath = @"C:\data\demo.db"
            }));
    }

    [Fact]
    public void BuildConnectionString_uses_default_ports()
    {
        var mysql = UserSession.BuildConnectionString(new ConnectionProfile
        {
            Kind = DatabaseKind.MySql,
            Host = "h",
            Port = 0,
            DatabaseName = "d",
            UserName = "u",
            Password = "p"
        });
        Assert.Contains("Port=3306", mysql);

        var pg = UserSession.BuildConnectionString(new ConnectionProfile
        {
            Kind = DatabaseKind.PostgreSql,
            Host = "h",
            Port = 0,
            DatabaseName = "d",
            UserName = "u",
            Password = "p"
        });
        Assert.Contains("Port=5432", pg);
    }
}
