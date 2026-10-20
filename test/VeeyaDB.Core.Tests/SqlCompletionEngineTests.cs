using VeeyaDB.Basis;
using VeeyaDB.Core;

namespace VeeyaDB.Core.Tests;

public class SqlCompletionEngineTests
{
    [Fact]
    public void Suggests_keywords_and_tables_for_prefix()
    {
        var result = SqlCompletionEngine.Complete(new SqlCompletionRequest
        {
            Text = "SEL",
            Caret = 3,
            Kind = DatabaseKind.SqlServer,
            Objects =
            [
                new CatalogObject { Name = "Orders", Kind = CatalogObjectKind.Table },
                new CatalogObject { Name = "Customers", Kind = CatalogObjectKind.Table }
            ]
        });

        Assert.Contains(result.Items, item => item.Kind == CompletionItemKind.Keyword && item.InsertText == "SELECT");
        Assert.DoesNotContain(result.Items, item => item.InsertText == "Orders");
    }

    [Fact]
    public void Suggests_table_by_prefix()
    {
        var result = SqlCompletionEngine.Complete(new SqlCompletionRequest
        {
            Text = "SELECT * FROM Ord",
            Caret = "SELECT * FROM Ord".Length,
            Kind = DatabaseKind.MySql,
            Objects =
            [
                new CatalogObject { Name = "Orders", Comment = "订单", Kind = CatalogObjectKind.Table },
                new CatalogObject { Name = "OrderItems", Kind = CatalogObjectKind.Table },
                new CatalogObject { Name = "Products", Kind = CatalogObjectKind.View }
            ]
        });

        Assert.Contains(result.Items, item => item.InsertText == "Orders");
        Assert.Contains(result.Items, item => item.InsertText == "OrderItems");
        Assert.DoesNotContain(result.Items, item => item.InsertText == "Products");
    }

    [Fact]
    public void Suggests_columns_after_table_dot()
    {
        var text = "SELECT o.Na";
        var result = SqlCompletionEngine.Complete(new SqlCompletionRequest
        {
            Text = text,
            Caret = text.Length,
            Kind = DatabaseKind.PostgreSql,
            Objects = [new CatalogObject { Name = "Orders", Kind = CatalogObjectKind.Table }],
            ColumnsByObject = new Dictionary<string, IReadOnlyList<ColumnNode>>(StringComparer.OrdinalIgnoreCase)
            {
                ["Orders"] =
                [
                    new ColumnNode { Name = "Id", DataType = "int" },
                    new ColumnNode { Name = "Name", Comment = "名称", DataType = "varchar" },
                    new ColumnNode { Name = "Amount", DataType = "decimal" }
                ]
            }
        });

        Assert.Equal("o", result.MemberOf);
        Assert.Contains(result.Items, item => item.InsertText == "Name");
        Assert.DoesNotContain(result.Items, item => item.InsertText == "Amount");
    }

    [Fact]
    public void Resolves_alias_to_table_columns()
    {
        var text = "SELECT * FROM Orders o WHERE o.";
        var result = SqlCompletionEngine.Complete(new SqlCompletionRequest
        {
            Text = text,
            Caret = text.Length,
            Kind = DatabaseKind.Sqlite,
            Objects = [new CatalogObject { Name = "Orders", Kind = CatalogObjectKind.Table }],
            ColumnsByObject = new Dictionary<string, IReadOnlyList<ColumnNode>>(StringComparer.OrdinalIgnoreCase)
            {
                ["Orders"] =
                [
                    new ColumnNode { Name = "Id" },
                    new ColumnNode { Name = "Total" }
                ],
                ["Customers"] =
                [
                    new ColumnNode { Name = "City" }
                ]
            }
        });

        Assert.Equal("o", result.MemberOf);
        Assert.Equal("Orders", result.ResolvedObject);
        Assert.Contains(result.Items, item => item.InsertText == "Id");
        Assert.Contains(result.Items, item => item.InsertText == "Total");
        Assert.DoesNotContain(result.Items, item => item.InsertText == "City");
    }

    [Fact]
    public void Does_not_complete_inside_string()
    {
        var text = "SELECT 'SEL";
        var result = SqlCompletionEngine.Complete(new SqlCompletionRequest
        {
            Text = text,
            Caret = text.Length,
            Kind = DatabaseKind.SqlServer,
            Objects = [new CatalogObject { Name = "Orders", Kind = CatalogObjectKind.Table }]
        });

        Assert.Empty(result.Items);
    }

    [Fact]
    public void Does_not_complete_inside_line_comment()
    {
        var text = "SELECT 1 -- SEL";
        var result = SqlCompletionEngine.Complete(new SqlCompletionRequest
        {
            Text = text,
            Caret = text.Length,
            Kind = DatabaseKind.MySql
        });

        Assert.Empty(result.Items);
    }
}
