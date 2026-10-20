using System.Collections.ObjectModel;
using VeeyaDB.Basis;

namespace VeeyaDB.Core;

/// <summary>
/// 一张表的设计稿。编辑的是副本，保存时与服务器快照做差异。
/// </summary>
public sealed class TableDesignModel
{
    /// <summary>服务器上的原表名。</summary>
    public string OriginalName { get; set; } = string.Empty;

    /// <summary>当前表名。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>模式名（SQL Server / PostgreSQL）。</summary>
    public string Schema { get; set; } = string.Empty;

    /// <summary>MySQL 库名；其它库可为空。</summary>
    public string Catalog { get; set; } = string.Empty;

    /// <summary>表注释。</summary>
    public string Comment { get; set; } = string.Empty;

    /// <summary>加载时的表注释，用于差异。</summary>
    public string OriginalComment { get; set; } = string.Empty;

    /// <summary>数据库种类。</summary>
    public DatabaseKind Kind { get; set; }

    /// <summary>连接是否只读。</summary>
    public bool IsReadOnly { get; set; }

    /// <summary>列集合。</summary>
    public ObservableCollection<ColumnDesignModel> Columns { get; } = [];

    /// <summary>显示用限定名。</summary>
    public string QualifiedName =>
        string.IsNullOrWhiteSpace(Schema) ? Name : $"{Schema}.{Name}";

    /// <summary>深拷贝（含列）。</summary>
    public TableDesignModel Clone()
    {
        var copy = new TableDesignModel
        {
            OriginalName = OriginalName,
            Name = Name,
            Schema = Schema,
            Catalog = Catalog,
            Comment = Comment,
            OriginalComment = OriginalComment,
            Kind = Kind,
            IsReadOnly = IsReadOnly
        };
        foreach (var column in Columns)
        {
            copy.Columns.Add(column.Clone());
        }

        return copy;
    }
}
