namespace VeeyaDB.Core;

/// <summary>
/// 表设计中的一列。OriginalName 为空表示新增列。
/// </summary>
public sealed class ColumnDesignModel
{
    /// <summary>服务器上的原列名；新增列为空。</summary>
    public string OriginalName { get; set; } = string.Empty;

    /// <summary>当前列名。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>类型名，如 varchar、int。</summary>
    public string DataType { get; set; } = string.Empty;

    /// <summary>完整类型，如 varchar(255)。优先用于 DDL。</summary>
    public string DataTypeFull { get; set; } = string.Empty;

    /// <summary>最大长度。</summary>
    public int MaxLength { get; set; }

    /// <summary>数值精度。</summary>
    public int Precision { get; set; }

    /// <summary>小数位。</summary>
    public int Scale { get; set; }

    /// <summary>是否可空。</summary>
    public bool IsNullable { get; set; } = true;

    /// <summary>是否主键。</summary>
    public bool IsPrimary { get; set; }

    /// <summary>是否自增。</summary>
    public bool IsIdentity { get; set; }

    /// <summary>默认值文本。</summary>
    public string DefaultValue { get; set; } = string.Empty;

    /// <summary>列注释。</summary>
    public string Comment { get; set; } = string.Empty;

    /// <summary>列顺序。</summary>
    public int Position { get; set; }

    /// <summary>是否为新增列。</summary>
    public bool IsNew => string.IsNullOrWhiteSpace(OriginalName);

    /// <summary>用于 DDL 的类型文本。</summary>
    public string ResolveTypeFull()
    {
        if (!string.IsNullOrWhiteSpace(DataTypeFull))
        {
            return DataTypeFull.Trim();
        }

        var type = string.IsNullOrWhiteSpace(DataType) ? "TEXT" : DataType.Trim();
        if (MaxLength > 0 && NeedsLength(type))
        {
            return $"{type}({MaxLength})";
        }

        if (Precision > 0 && NeedsPrecision(type))
        {
            return Scale > 0 ? $"{type}({Precision},{Scale})" : $"{type}({Precision})";
        }

        return type;
    }

    /// <summary>深拷贝。</summary>
    public ColumnDesignModel Clone() => new()
    {
        OriginalName = OriginalName,
        Name = Name,
        DataType = DataType,
        DataTypeFull = DataTypeFull,
        MaxLength = MaxLength,
        Precision = Precision,
        Scale = Scale,
        IsNullable = IsNullable,
        IsPrimary = IsPrimary,
        IsIdentity = IsIdentity,
        DefaultValue = DefaultValue,
        Comment = Comment,
        Position = Position
    };

    private static bool NeedsLength(string type)
    {
        var t = type.ToLowerInvariant();
        return t is "varchar" or "nvarchar" or "char" or "nchar" or "character varying" or "character";
    }

    private static bool NeedsPrecision(string type)
    {
        var t = type.ToLowerInvariant();
        return t is "decimal" or "numeric" or "number";
    }
}
