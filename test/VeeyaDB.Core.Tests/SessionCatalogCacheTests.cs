using VeeyaDB.Core;

namespace VeeyaDB.Core.Tests;

public class SessionCatalogCacheTests
{
    [Fact]
    public void Put_and_get_objects()
    {
        var cache = new SessionCatalogCache();
        cache.PutObjects(1, "demo", string.Empty,
        [
            new CatalogObject { Name = "Orders", Kind = CatalogObjectKind.Table },
            new CatalogObject { Name = "v_orders", Kind = CatalogObjectKind.View }
        ]);

        var objects = cache.GetObjects(1, "demo", string.Empty);
        Assert.Equal(2, objects.Count);
        Assert.Contains(objects, item => item.Name == "Orders");
    }

    [Fact]
    public async Task GetOrLoadColumns_caches_and_shares_load()
    {
        var cache = new SessionCatalogCache();
        var loads = 0;
        Task<IReadOnlyList<ColumnNode>> Loader(CancellationToken _)
        {
            loads++;
            return Task.FromResult<IReadOnlyList<ColumnNode>>(
            [
                new ColumnNode { Name = "Id" }
            ]);
        }

        var first = cache.GetOrLoadColumnsAsync(1, "demo", string.Empty, "Orders", Loader, CancellationToken.None);
        var second = cache.GetOrLoadColumnsAsync(1, "demo", string.Empty, "Orders", Loader, CancellationToken.None);
        var columns = await Task.WhenAll(first, second);

        Assert.Equal(1, loads);
        Assert.Single(columns[0]);
        Assert.True(cache.TryGetColumns(1, "demo", string.Empty, "Orders", out var cached));
        Assert.Single(cached);
    }

    [Fact]
    public void Invalidate_by_database()
    {
        var cache = new SessionCatalogCache();
        cache.PutObjects(1, "a", string.Empty, [new CatalogObject { Name = "T1", Kind = CatalogObjectKind.Table }]);
        cache.PutObjects(1, "b", string.Empty, [new CatalogObject { Name = "T2", Kind = CatalogObjectKind.Table }]);
        cache.PutColumns(1, "a", string.Empty, "T1", [new ColumnNode { Name = "Id" }]);

        cache.Invalidate(1, "a");

        Assert.Empty(cache.GetObjects(1, "a", string.Empty));
        Assert.Single(cache.GetObjects(1, "b", string.Empty));
        Assert.False(cache.TryGetColumns(1, "a", string.Empty, "T1", out _));
    }
}
