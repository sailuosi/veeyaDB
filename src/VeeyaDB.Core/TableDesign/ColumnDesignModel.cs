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
        var hasExplicitType = !string.IsNullOrWhiteSpace(DataType);
        var type = hasExplicitType ? DataType.Trim() : string.Empty;
        if (string.IsNullOrWhiteSpace(type) && !string.IsNullOrWhiteSpace(DataTypeFull))
        {
            type = StripTypeArgs(DataTypeFull);
        }

        if (string.IsNullOrWhiteSpace(type))
        {
            type = "TEXT";
        }

        if (MaxLength > 0 && NeedsLength(type))
        {
            return $"{type}({MaxLength})";
        }

        if ((Precision > 0 || Scale > 0) && NeedsPrecision(type))
        {
            var precision = Precision > 0 ? Precision : MaxLength;
            return Scale > 0 ? $"{type}({precision},{Scale})" : $"{type}({precision})";
        }

        // 已单独维护基础类型时，以 DataType 为准，避免旧的 DataTypeFull 覆盖编辑结果。
        if (hasExplicitType)
        {
            return type;
        }

        if (!string.IsNullOrWhiteSpace(DataTypeFull))
        {
            return DataTypeFull.Trim();
        }

        return type;
    }

    /// <summary>
    /// 从完整类型文本解析出基础类型、长度、精度、小数位，并回填到本列。
    /// </summary>
    public void NormalizeTypeParts()
    {
        var source = !string.IsNullOrWhiteSpace(DataTypeFull) ? DataTypeFull : DataType;
        ApplyTypeText(source, overwriteMeasures: false);
    }

    /// <summary>
    /// 按用户输入/下拉选择应用类型。可带长度如 varchar(50)、decimal(10,2)。
    /// </summary>
    public void ApplyTypeText(string? text, bool overwriteMeasures = true)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var source = text.Trim();
        if (TryParseTypeArgs(source, out var baseType, out var first, out var second))
        {
            DataType = baseType;
            if (NeedsPrecision(baseType))
            {
                if (overwriteMeasures || Precision <= 0)
                {
                    if (first > 0)
                    {
                        Precision = first;
                    }
                }

                if (overwriteMeasures || Scale <= 0)
                {
                    if (second >= 0)
                    {
                        Scale = second;
                    }
                }

                if (Precision <= 0 && MaxLength > 0)
                {
                    Precision = MaxLength;
                }
            }
            else if (NeedsLength(baseType) || first > 0)
            {
                if (overwriteMeasures || MaxLength <= 0)
                {
                    if (first > 0)
                    {
                        MaxLength = first;
                    }
                }
            }
        }
        else
        {
            DataType = source;
        }

        if (NeedsPrecision(DataType) && Precision <= 0 && MaxLength > 0)
        {
            Precision = MaxLength;
        }

        DataTypeFull = ResolveTypeFull();
    }

    /// <summary>用另一列的可编辑字段覆盖本列（保留 OriginalName / Position 由调用方决定）。</summary>
    public void CopyEditableFrom(ColumnDesignModel source)
    {
        Name = source.Name;
        DataType = source.DataType;
        DataTypeFull = source.DataTypeFull;
        MaxLength = source.MaxLength;
        Precision = source.Precision;
        Scale = source.Scale;
        IsNullable = source.IsNullable;
        IsPrimary = source.IsPrimary;
        IsIdentity = source.IsIdentity;
        DefaultValue = source.DefaultValue;
        Comment = source.Comment;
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

    internal static bool NeedsLength(string type)
    {
        var t = StripTypeArgs(type).ToLowerInvariant();
        return t is "varchar" or "nvarchar" or "char" or "nchar"
            or "character varying" or "character" or "varbinary" or "binary";
    }

    internal static bool NeedsPrecision(string type)
    {
        var t = StripTypeArgs(type).ToLowerInvariant();
        return t is "decimal" or "numeric" or "number" or "dec" or "fixed";
    }

    private static string StripTypeArgs(string type)
    {
        var text = type.Trim();
        var open = text.IndexOf('(');
        return open > 0 ? text[..open].Trim() : text;
    }

    private static bool TryParseTypeArgs(string source, out string baseType, out int first, out int second)
    {
        baseType = StripTypeArgs(source);
        first = 0;
        second = -1;
        var open = source.IndexOf('(');
        var close = source.LastIndexOf(')');
        if (open <= 0 || close <= open)
        {
            return false;
        }

        var args = source[(open + 1)..close].Trim();
        if (string.IsNullOrWhiteSpace(args))
        {
            return false;
        }

        var parts = args.Split(',');
        if (!int.TryParse(parts[0].Trim(), out first))
        {
            first = 0;
            return false;
        }

        if (parts.Length > 1 && int.TryParse(parts[1].Trim(), out var scale))
        {
            second = scale;
        }

        return true;
    }
}
