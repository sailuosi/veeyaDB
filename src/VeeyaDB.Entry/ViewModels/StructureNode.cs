using System.Collections.ObjectModel;
using VeeyaDB.Basis;
using VeeyaDB.Core;

namespace VeeyaDB.Entry.ViewModels;

/// <summary>
/// 左侧结构树节点。
/// 层级：连接 → 数据库 →（SQL Server / PostgreSQL）模式 → 表；MySQL 无模式层；SQLite 连接下直接是表。
/// </summary>
public sealed class StructureNode
{
    /// <summary>子节点。</summary>
    public ObservableCollection<StructureNode> Children { get; } = [];

    /// <summary>连接位。库、模式、表节点为空。</summary>
    public ConnectionProfile? Profile { get; set; }

    /// <summary>数据库名。连接节点为空；模式/表节点继承所属库。</summary>
    public string? DatabaseName { get; init; }

    /// <summary>模式名（如 public、dbo）。仅 SQL Server / PostgreSQL 的模式节点与其下表使用。</summary>
    public string? SchemaName { get; init; }

    /// <summary>表。连接、库、模式节点为空。</summary>
    public TableNode? Table { get; init; }

    /// <summary>占位子节点，用来让树显示展开箭头。</summary>
    public bool IsPlaceholder { get; init; }

    /// <summary>节点标题。</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>是否为连接配置根节点（可编辑 / 复制 / 删除连接）。</summary>
    public bool IsConnectionNode =>
        Profile is not null && Table is null && !IsPlaceholder;

    /// <summary>是否为表节点（可打开表设计）。</summary>
    public bool IsTableNode => Table is not null && !IsPlaceholder;

    /// <summary>是否为数据库节点（其下是模式或表）。</summary>
    public bool IsDatabaseNode =>
        Profile is null && Table is null && !IsPlaceholder
        && DatabaseName is not null && SchemaName is null;

    /// <summary>是否为模式节点（其下是表）。</summary>
    public bool IsSchemaNode =>
        Profile is null && Table is null && !IsPlaceholder
        && SchemaName is not null;

    /// <summary>图标种类。连接节点按数据库类型区分。</summary>
    public string IconKind
    {
        get
        {
            if (IsPlaceholder)
            {
                return "Loading";
            }

            if (Table is not null)
            {
                return "Table";
            }

            if (IsSchemaNode)
            {
                return "Schema";
            }

            if (IsDatabaseNode)
            {
                return "Database";
            }

            if (IsConnectionNode)
            {
                return Profile!.Kind switch
                {
                    DatabaseKind.SqlServer => "SqlServer",
                    DatabaseKind.MySql => "MySql",
                    DatabaseKind.PostgreSql => "PostgreSql",
                    DatabaseKind.Sqlite => "Sqlite",
                    _ => "Database"
                };
            }

            return "Database";
        }
    }

    /// <summary>父节点。</summary>
    public StructureNode? Parent { get; init; }

    /// <summary>这个节点所属的连接位。</summary>
    public ConnectionProfile? Owner
    {
        get
        {
            for (var node = this; node is not null; node = node.Parent)
            {
                if (node.Profile is not null)
                {
                    return node.Profile;
                }
            }

            return null;
        }
    }

    /// <summary>是否已经加载过子节点。</summary>
    public bool Loaded { get; set; }
}
