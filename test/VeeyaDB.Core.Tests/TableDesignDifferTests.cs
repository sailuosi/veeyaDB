using VeeyaDB.Basis;
using VeeyaDB.Core;

namespace VeeyaDB.Core.Tests;

public class TableDesignDifferTests
{
    [Fact]
    public void Sqlite_add_column_does_not_rebuild()
    {
        var baseline = SampleSqlite("Orders", ("Id", "INTEGER", true), ("Name", "TEXT", false));
        var draft = baseline.Clone();
        draft.Columns.Add(new ColumnDesignModel
        {
            Name = "Note",
            DataType = "TEXT",
            DataTypeFull = "TEXT",
            IsNullable = true
        });

        Assert.False(TableDesignDiffer.NeedsSqliteRebuild(baseline, draft));
    }

    [Fact]
    public void Sqlite_drop_column_needs_rebuild()
    {
        var baseline = SampleSqlite("Orders", ("Id", "INTEGER", true), ("Name", "TEXT", false));
        var draft = baseline.Clone();
        draft.Columns.RemoveAt(1);

        Assert.True(TableDesignDiffer.NeedsSqliteRebuild(baseline, draft));
        var batch = TableDesignDiffer.BuildSqliteRebuild(baseline, draft);
        Assert.Equal(4, batch.Statements.Count);
        Assert.Contains("CREATE TABLE", batch.Statements[0].Sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("INSERT INTO", batch.Statements[1].Sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("DROP TABLE", batch.Statements[2].Sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("RENAME TO", batch.Statements[3].Sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"Id\"", batch.Statements[0].Sql);
        Assert.DoesNotContain("\"Name\"", batch.Statements[0].Sql);
    }

    [Fact]
    public void Sqlite_type_change_rebuild_snapshot()
    {
        var baseline = SampleSqlite("demo", ("Id", "INTEGER", true), ("Amt", "TEXT", false));
        var draft = baseline.Clone();
        draft.Columns[1].DataType = "REAL";
        draft.Columns[1].DataTypeFull = "REAL";

        var batch = TableDesignDiffer.BuildSqliteRebuild(baseline, draft);
        var script = batch.CombinedText;
        Assert.Contains("重建表：创建新表结构", script);
        Assert.Contains("\"Amt\" REAL", batch.Statements[0].Sql);
        Assert.Contains("SELECT \"Id\", \"Amt\" FROM \"demo\"", batch.Statements[1].Sql);
    }

    [Fact]
    public void Sqlite_rename_column_in_rebuild_maps_old_name()
    {
        var baseline = SampleSqlite("t", ("a", "TEXT", false));
        var draft = baseline.Clone();
        draft.Columns[0].Name = "b";
        draft.Columns[0].DataType = "INTEGER";
        draft.Columns[0].DataTypeFull = "INTEGER";

        var batch = TableDesignDiffer.BuildSqliteRebuild(baseline, draft);
        Assert.Contains("\"b\" INTEGER", batch.Statements[0].Sql);
        Assert.Contains("INSERT INTO", batch.Statements[1].Sql);
        Assert.Contains("\"b\"", batch.Statements[1].Sql);
        Assert.Contains("\"a\"", batch.Statements[1].Sql);
    }

    [Fact]
    public async Task Diff_add_column_via_sqlite_session()
    {
        var path = Path.Combine(Path.GetTempPath(), "veeya-ddl-" + Guid.NewGuid().ToString("N") + ".db");
        await File.WriteAllBytesAsync(path, []);
        try
        {
            var profile = new ConnectionProfile
            {
                Kind = DatabaseKind.Sqlite,
                Name = "t",
                FilePath = path,
                Slot = 100 + Random.Shared.Next(1, 800)
            };
            using var session = UserSession.Open(profile);
            await session.ExecuteDdlBatchAsync(new ScriptBatch
            {
                Statements =
                [
                    new DdlStatement
                    {
                        Intent = "建表",
                        Sql = "CREATE TABLE Orders (Id INTEGER PRIMARY KEY, Name TEXT)"
                    }
                ]
            }, CancellationToken.None);

            var baseline = await session.LoadTableDesignAsync(null, null, "Orders", null, CancellationToken.None);
            var draft = baseline.Clone();
            draft.Columns.Add(new ColumnDesignModel
            {
                Name = "Note",
                DataType = "TEXT",
                DataTypeFull = "TEXT",
                IsNullable = true
            });

            var batch = session.DiffTableDesign(baseline, draft);
            Assert.False(batch.IsEmpty);
            Assert.Contains(batch.Statements, s => s.Intent.Contains("添加列", StringComparison.Ordinal));
            Assert.Contains("Note", batch.CombinedText, StringComparison.OrdinalIgnoreCase);

            var result = await session.ExecuteDdlBatchAsync(batch, CancellationToken.None);
            Assert.True(result.Succeeded, result.ErrorMessage);
            var reloaded = await session.LoadTableDesignAsync(null, null, "Orders", null, CancellationToken.None);
            Assert.Contains(reloaded.Columns, c => c.Name.Equals("Note", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            try
            {
                File.Delete(path);
            }
            catch
            {
                // ignore
            }
        }
    }

    [Fact]
    public async Task Read_only_rejects_ddl_batch()
    {
        var path = Path.Combine(Path.GetTempPath(), "veeya-ro-" + Guid.NewGuid().ToString("N") + ".db");
        await File.WriteAllBytesAsync(path, []);
        try
        {
            var profile = new ConnectionProfile
            {
                Kind = DatabaseKind.Sqlite,
                Name = "ro",
                FilePath = path,
                Slot = 100 + Random.Shared.Next(1, 800),
                IsReadOnly = true
            };
            using var session = UserSession.Open(profile);
            var result = await session.ExecuteDdlBatchAsync(new ScriptBatch
            {
                Statements = [new DdlStatement { Intent = "x", Sql = "CREATE TABLE t(a INTEGER)" }]
            }, CancellationToken.None);
            Assert.False(result.Succeeded);
            Assert.Contains("只读", result.ErrorMessage);
        }
        finally
        {
            try
            {
                File.Delete(path);
            }
            catch
            {
                // ignore
            }
        }
    }

    private static TableDesignModel SampleSqlite(string name, params (string Name, string Type, bool Pk)[] columns)
    {
        var model = new TableDesignModel
        {
            OriginalName = name,
            Name = name,
            Kind = DatabaseKind.Sqlite
        };
        var i = 0;
        foreach (var (colName, type, pk) in columns)
        {
            model.Columns.Add(new ColumnDesignModel
            {
                OriginalName = colName,
                Name = colName,
                DataType = type,
                DataTypeFull = type,
                IsPrimary = pk,
                IsNullable = !pk,
                Position = i++
            });
        }

        return model;
    }
}
