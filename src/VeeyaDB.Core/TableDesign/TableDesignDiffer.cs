using mooSQL.data;
using VeeyaDB.Basis;

namespace VeeyaDB.Core;

/// <summary>
/// 比较设计稿与服务器快照，生成有序 DDL 批次。
/// </summary>
public static class TableDesignDiffer
{
    /// <summary>
    /// 生成差异脚本。<paramref name="database"/> 用于走方言 DDLBuilder；SQLite 重建路径不依赖它的 ALTER 能力。
    /// </summary>
    public static ScriptBatch Diff(TableDesignModel baseline, TableDesignModel draft, DBInstance database)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(database);

        if (draft.Kind == DatabaseKind.Sqlite && NeedsSqliteRebuild(baseline, draft))
        {
            return BuildSqliteRebuild(baseline, draft);
        }

        var statements = new List<DdlStatement>();
        var ddl = database.useDDL();
        var tableName = ResolvePhysicalName(baseline);
        var draftTableName = ResolvePhysicalName(draft);

        if (!NamesEqual(baseline.OriginalName, draft.Name))
        {
            var rename = ddl.toRenameTable(tableName, Qualify(draft.Schema, draft.Name, draft.Kind));
            statements.Add(new DdlStatement
            {
                Intent = $"重命名表 {tableName} → {draft.Name}",
                Sql = rename.sql ?? rename.ToString() ?? string.Empty
            });
            tableName = Qualify(draft.Schema, draft.Name, draft.Kind);
        }
        else
        {
            tableName = draftTableName;
        }

        if (!string.Equals(baseline.OriginalComment ?? string.Empty, draft.Comment ?? string.Empty, StringComparison.Ordinal))
        {
            var captionSql = ddl.toAddTableCaption(tableName, draft.Comment ?? string.Empty);
            if (!string.IsNullOrWhiteSpace(captionSql))
            {
                statements.Add(new DdlStatement
                {
                    Intent = "更新表注释",
                    Sql = captionSql
                });
            }
        }

        var baselineByOriginal = baseline.Columns
            .Where(c => !string.IsNullOrWhiteSpace(c.OriginalName) || !string.IsNullOrWhiteSpace(c.Name))
            .ToDictionary(
                c => string.IsNullOrWhiteSpace(c.OriginalName) ? c.Name : c.OriginalName,
                StringComparer.OrdinalIgnoreCase);

        var keptOriginals = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var column in draft.Columns)
        {
            if (string.IsNullOrWhiteSpace(column.Name))
            {
                continue;
            }

            if (column.IsNew)
            {
                var info = ToDbColumn(column);
                var addSql = ddl.toAddColumn(tableName, info);
                statements.Add(new DdlStatement
                {
                    Intent = $"添加列 {column.Name}",
                    Sql = addSql
                });
                AppendColumnCaption(statements, ddl, tableName, column);
                continue;
            }

            var key = column.OriginalName;
            keptOriginals.Add(key);
            if (!baselineByOriginal.TryGetValue(key, out var old))
            {
                var info = ToDbColumn(column);
                statements.Add(new DdlStatement
                {
                    Intent = $"添加列 {column.Name}",
                    Sql = ddl.toAddColumn(tableName, info)
                });
                AppendColumnCaption(statements, ddl, tableName, column);
                continue;
            }

            var currentName = old.Name;
            if (!NamesEqual(old.Name, column.Name))
            {
                var renameCol = ddl.toRenameColumn(tableName, old.Name, column.Name);
                statements.Add(new DdlStatement
                {
                    Intent = $"重命名列 {old.Name} → {column.Name}",
                    Sql = renameCol.sql ?? string.Empty
                });
                currentName = column.Name;
            }

            if (ColumnDefinitionChanged(old, column))
            {
                var info = ToDbColumn(column);
                info.Name = currentName;
                statements.Add(new DdlStatement
                {
                    Intent = $"修改列 {currentName}",
                    Sql = ddl.toUpdateColumn(tableName, info)
                });
            }

            if (!string.Equals(old.Comment ?? string.Empty, column.Comment ?? string.Empty, StringComparison.Ordinal))
            {
                AppendColumnCaption(statements, ddl, tableName, column, currentName);
            }
        }

        foreach (var old in baseline.Columns)
        {
            var key = string.IsNullOrWhiteSpace(old.OriginalName) ? old.Name : old.OriginalName;
            if (string.IsNullOrWhiteSpace(key) || keptOriginals.Contains(key))
            {
                continue;
            }

            var drop = ddl.toDropColumn(tableName, old.Name);
            statements.Add(new DdlStatement
            {
                Intent = $"删除列 {old.Name}",
                Sql = drop.sql ?? string.Empty
            });
        }

        return new ScriptBatch
        {
            Statements = statements
                .Where(s => !string.IsNullOrWhiteSpace(s.Sql))
                .ToList()
        };
    }

    /// <summary>SQLite 是否需要重建表（改类型、删列、改主键等）。</summary>
    public static bool NeedsSqliteRebuild(TableDesignModel baseline, TableDesignModel draft)
    {
        if (draft.Kind != DatabaseKind.Sqlite)
        {
            return false;
        }

        var draftKeys = draft.Columns
            .Where(c => !c.IsNew)
            .Select(c => c.OriginalName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var old in baseline.Columns)
        {
            var key = string.IsNullOrWhiteSpace(old.OriginalName) ? old.Name : old.OriginalName;
            if (!draftKeys.Contains(key))
            {
                return true; // 删列
            }
        }

        foreach (var column in draft.Columns.Where(c => !c.IsNew))
        {
            var old = baseline.Columns.FirstOrDefault(c =>
                NamesEqual(string.IsNullOrWhiteSpace(c.OriginalName) ? c.Name : c.OriginalName, column.OriginalName));
            if (old is null)
            {
                continue;
            }

            if (ColumnDefinitionChanged(old, column) || old.IsPrimary != column.IsPrimary)
            {
                return true;
            }
        }

        // 仅加列、改表名、改注释、重命名列 → 不重建
        return false;
    }

    /// <summary>生成 SQLite 重建脚本（建新表 → 拷贝 → 删旧 → 重命名）。</summary>
    public static ScriptBatch BuildSqliteRebuild(TableDesignModel baseline, TableDesignModel draft)
    {
        var oldName = QuoteIdent(baseline.OriginalName);
        var newPhysical = QuoteIdent(draft.Name);
        var tempName = QuoteIdent("__veeya_" + Guid.NewGuid().ToString("N")[..8]);
        var createCols = string.Join(",\n  ", draft.Columns
            .Where(c => !string.IsNullOrWhiteSpace(c.Name))
            .Select(FormatSqliteColumn));
        var pkCols = draft.Columns.Where(c => c.IsPrimary && !string.IsNullOrWhiteSpace(c.Name)).Select(c => QuoteIdent(c.Name)).ToList();
        if (pkCols.Count > 0)
        {
            createCols += ",\n  PRIMARY KEY (" + string.Join(", ", pkCols) + ")";
        }

        var createSql = $"CREATE TABLE {tempName} (\n  {createCols}\n)";

        var copyPairs = new List<(string Dest, string Src)>();
        foreach (var column in draft.Columns.Where(c => !string.IsNullOrWhiteSpace(c.Name)))
        {
            if (column.IsNew)
            {
                continue;
            }

            var old = baseline.Columns.FirstOrDefault(c =>
                NamesEqual(string.IsNullOrWhiteSpace(c.OriginalName) ? c.Name : c.OriginalName, column.OriginalName));
            if (old is not null)
            {
                copyPairs.Add((QuoteIdent(column.Name), QuoteIdent(old.Name)));
            }
        }

        var statements = new List<DdlStatement>
        {
            new() { Intent = "重建表：创建新表结构", Sql = createSql }
        };

        if (copyPairs.Count > 0)
        {
            var dest = string.Join(", ", copyPairs.Select(p => p.Dest));
            var src = string.Join(", ", copyPairs.Select(p => p.Src));
            statements.Add(new DdlStatement
            {
                Intent = "重建表：拷贝数据",
                Sql = $"INSERT INTO {tempName} ({dest}) SELECT {src} FROM {oldName}"
            });
        }

        statements.Add(new DdlStatement
        {
            Intent = "重建表：删除旧表",
            Sql = $"DROP TABLE {oldName}"
        });
        statements.Add(new DdlStatement
        {
            Intent = "重建表：重命名新表",
            Sql = $"ALTER TABLE {tempName} RENAME TO {newPhysical}"
        });

        return new ScriptBatch { Statements = statements };
    }

    private static void AppendColumnCaption(
        List<DdlStatement> statements,
        DDLBuilder ddl,
        string tableName,
        ColumnDesignModel column,
        string? withName = null)
    {
        if (string.IsNullOrWhiteSpace(column.Comment))
        {
            return;
        }

        var name = withName ?? column.Name;
        var sql = ddl.toAddColumnCaption(name, tableName, column.Comment);
        if (!string.IsNullOrWhiteSpace(sql))
        {
            statements.Add(new DdlStatement
            {
                Intent = $"更新列注释 {name}",
                Sql = sql
            });
        }
    }

    private static bool ColumnDefinitionChanged(ColumnDesignModel old, ColumnDesignModel neu)
    {
        return !string.Equals(old.ResolveTypeFull(), neu.ResolveTypeFull(), StringComparison.OrdinalIgnoreCase)
            || old.IsNullable != neu.IsNullable
            || !string.Equals(old.DefaultValue ?? string.Empty, neu.DefaultValue ?? string.Empty, StringComparison.Ordinal)
            || old.IsIdentity != neu.IsIdentity;
    }

    private static DbColumnInfo ToDbColumn(ColumnDesignModel column) => new()
    {
        Name = column.Name,
        DbTypeText = column.DataType,
        DbTypeTextFull = column.ResolveTypeFull(),
        MaxLength = column.MaxLength,
        Precision = column.Precision,
        Scale = column.Scale,
        IsNullable = column.IsNullable,
        IsPrimary = column.IsPrimary,
        IsIdentity = column.IsIdentity,
        DefaultValue = column.DefaultValue,
        Comment = column.Comment,
        Position = column.Position
    };

    private static string ResolvePhysicalName(TableDesignModel model) =>
        Qualify(model.Schema, string.IsNullOrWhiteSpace(model.Name) ? model.OriginalName : model.Name, model.Kind);

    private static string Qualify(string schema, string name, DatabaseKind kind)
    {
        if (string.IsNullOrWhiteSpace(schema) || kind is DatabaseKind.MySql or DatabaseKind.Sqlite)
        {
            return name;
        }

        return $"{schema}.{name}";
    }

    private static string FormatSqliteColumn(ColumnDesignModel column)
    {
        var type = column.ResolveTypeFull();
        var nullSql = column.IsNullable ? string.Empty : " NOT NULL";
        var defaultSql = string.IsNullOrWhiteSpace(column.DefaultValue)
            ? string.Empty
            : " DEFAULT " + column.DefaultValue;
        return $"{QuoteIdent(column.Name)} {type}{nullSql}{defaultSql}";
    }

    private static string QuoteIdent(string name) => "\"" + name.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private static bool NamesEqual(string? a, string? b) =>
        string.Equals(a ?? string.Empty, b ?? string.Empty, StringComparison.OrdinalIgnoreCase);
}
