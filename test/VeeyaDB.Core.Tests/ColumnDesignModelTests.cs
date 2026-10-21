using VeeyaDB.Core;

namespace VeeyaDB.Core.Tests;

public class ColumnDesignModelTests
{
    [Fact]
    public void NormalizeTypeParts_parses_varchar_length()
    {
        var column = new ColumnDesignModel
        {
            DataTypeFull = "varchar(255)"
        };

        column.NormalizeTypeParts();

        Assert.Equal("varchar", column.DataType);
        Assert.Equal(255, column.MaxLength);
        Assert.Equal("varchar(255)", column.ResolveTypeFull());
    }

    [Fact]
    public void NormalizeTypeParts_parses_decimal_precision_scale()
    {
        var column = new ColumnDesignModel
        {
            DataTypeFull = "decimal(10,2)"
        };

        column.NormalizeTypeParts();

        Assert.Equal("decimal", column.DataType);
        Assert.Equal(10, column.Precision);
        Assert.Equal(2, column.Scale);
        Assert.Equal("decimal(10,2)", column.ResolveTypeFull());
    }

    [Fact]
    public void ResolveTypeFull_uses_edited_length_over_stale_full_type()
    {
        var column = new ColumnDesignModel
        {
            DataType = "varchar",
            DataTypeFull = "varchar(255)",
            MaxLength = 100
        };

        Assert.Equal("varchar(100)", column.ResolveTypeFull());
    }

    [Fact]
    public void NormalizeTypeParts_promotes_mysql_style_maxlength_to_precision()
    {
        var column = new ColumnDesignModel
        {
            DataType = "decimal",
            MaxLength = 12,
            Scale = 4
        };

        column.NormalizeTypeParts();

        Assert.Equal(12, column.Precision);
        Assert.Equal("decimal(12,4)", column.ResolveTypeFull());
    }

    [Fact]
    public void ApplyTypeText_overwrites_length_from_dropdown_choice()
    {
        var column = new ColumnDesignModel
        {
            DataType = "varchar",
            MaxLength = 255
        };

        column.ApplyTypeText("varchar(50)");

        Assert.Equal("varchar", column.DataType);
        Assert.Equal(50, column.MaxLength);
        Assert.Equal("varchar(50)", column.ResolveTypeFull());
    }
}
