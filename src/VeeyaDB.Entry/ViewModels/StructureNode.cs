using System.Collections.ObjectModel;
using VeeyaDB.Basis;
using VeeyaDB.Core;

namespace VeeyaDB.Entry.ViewModels;

/// <summary>
/// 左侧结构树节点。
/// </summary>
public sealed class StructureNode
{
    /// <summary>子节点。</summary>
    public ObservableCollection<StructureNode> Children { get; } = [];

    /// <summary>连接位。库节点和表节点为空。</summary>
    public ConnectionProfile? Profile { get; init; }

    /// <summary>库名。连接节点和表节点为空。</summary>
    public string? SchemaName { get; init; }

    /// <summary>表。连接节点和库节点为空。</summary>
    public TableNode? Table { get; init; }

    /// <summary>占位子节点，用来让树显示展开箭头。</summary>
    public bool IsPlaceholder { get; init; }

    /// <summary>节点标题。</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>图标种类：数据库产品、库、表或加载占位。</summary>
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

            if (SchemaName is not null)
            {
                return "Database";
            }

            return Profile?.Kind switch
            {
                DatabaseKind.SqlServer => "SqlServer",
                DatabaseKind.MySql => "MySql",
                DatabaseKind.PostgreSql => "PostgreSql",
                DatabaseKind.Sqlite => "Sqlite",
                _ => "Database"
            };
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
