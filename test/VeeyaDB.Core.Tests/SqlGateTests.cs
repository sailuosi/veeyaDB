using VeeyaDB.Core;

namespace VeeyaDB.Core.Tests;

public class SqlGateTests
{
    [Fact]
    public void Read_only_rejects_update()
    {
        var decision = SqlGate.Evaluate("UPDATE t SET a = 1 WHERE id = 1", readOnly: true, allowUnconditionalWrite: true);
        Assert.Equal(GateDecision.RejectReadOnly, decision);
    }

    [Fact]
    public void Read_only_allows_select()
    {
        var decision = SqlGate.Evaluate("SELECT 1", readOnly: true, allowUnconditionalWrite: false);
        Assert.Equal(GateDecision.Allow, decision);
    }

    [Fact]
    public void Rejects_update_without_where()
    {
        var decision = SqlGate.Evaluate("UPDATE t SET a = 1", readOnly: false, allowUnconditionalWrite: false);
        Assert.Equal(GateDecision.RejectUnconditionalWrite, decision);
    }

    [Fact]
    public void Allows_where_and_ignores_where_inside_subquery()
    {
        Assert.Equal(GateDecision.Allow, SqlGate.Evaluate("DELETE FROM t WHERE id = 1", false, false));
        Assert.Equal(
            GateDecision.RejectUnconditionalWrite,
            SqlGate.Evaluate("UPDATE t SET a = (SELECT 1 WHERE x = 1)", false, false));
    }

    [Fact]
    public void Ignores_where_written_inside_comment()
    {
        var decision = SqlGate.Evaluate("DELETE FROM t -- WHERE id = 1", false, false);
        Assert.Equal(GateDecision.RejectUnconditionalWrite, decision);
    }
}
