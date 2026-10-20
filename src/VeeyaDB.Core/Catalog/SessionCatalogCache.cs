namespace VeeyaDB.Core;

/// <summary>
/// 会话级目录缓存。结构树写入，编辑器补全读取。
/// </summary>
public sealed class SessionCatalogCache
{
    private readonly object _gate = new();
    private readonly Dictionary<string, SchemaBucket> _schemas = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IReadOnlyList<ColumnNode>> _columns = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Task<IReadOnlyList<ColumnNode>>> _loading = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>写入指定库下的表或视图清单（覆盖该库已有对象列表）。</summary>
    public void PutObjects(int slot, string database, string schema, IEnumerable<CatalogObject> objects)
    {
        var key = SchemaKey(slot, database, schema);
        var list = objects
            .Where(item => !string.IsNullOrWhiteSpace(item.Name))
            .GroupBy(item => ObjectKey(item.Schema, item.Name), StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToList();

        lock (_gate)
        {
            _schemas[key] = new SchemaBucket(list);
            var prefix = ObjectPrefix(slot, database, schema);
            foreach (var existing in _columns.Keys.Where(item => item.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList())
            {
                _columns.Remove(existing);
            }
        }
    }

    /// <summary>读取指定库下已缓存的表和视图。</summary>
    public IReadOnlyList<CatalogObject> GetObjects(int slot, string database, string schema)
    {
        lock (_gate)
        {
            return _schemas.TryGetValue(SchemaKey(slot, database, schema), out var bucket)
                ? bucket.Objects
                : [];
        }
    }

    /// <summary>尝试读取已缓存的列。</summary>
    public bool TryGetColumns(int slot, string database, string schema, string objectName, out IReadOnlyList<ColumnNode> columns)
    {
        lock (_gate)
        {
            if (_columns.TryGetValue(ColumnKey(slot, database, schema, objectName), out var cached))
            {
                columns = cached;
                return true;
            }
        }

        columns = [];
        return false;
    }

    /// <summary>写入列缓存。</summary>
    public void PutColumns(int slot, string database, string schema, string objectName, IReadOnlyList<ColumnNode> columns)
    {
        lock (_gate)
        {
            _columns[ColumnKey(slot, database, schema, objectName)] = columns;
        }
    }

    /// <summary>按需加载列；并发请求共用同一次加载。</summary>
    public async Task<IReadOnlyList<ColumnNode>> GetOrLoadColumnsAsync(
        int slot,
        string database,
        string schema,
        string objectName,
        Func<CancellationToken, Task<IReadOnlyList<ColumnNode>>> loader,
        CancellationToken cancellationToken)
    {
        if (TryGetColumns(slot, database, schema, objectName, out var cached))
        {
            return cached;
        }

        var key = ColumnKey(slot, database, schema, objectName);
        Task<IReadOnlyList<ColumnNode>> task;
        lock (_gate)
        {
            if (_columns.TryGetValue(key, out cached))
            {
                return cached;
            }

            if (!_loading.TryGetValue(key, out task!))
            {
                task = LoadColumnsAsync(slot, database, schema, objectName, loader, cancellationToken);
                _loading[key] = task;
            }
        }

        try
        {
            return await task.ConfigureAwait(false);
        }
        finally
        {
            lock (_gate)
            {
                _loading.Remove(key);
            }
        }
    }

    /// <summary>作废连接位下的缓存；database 为空时清掉该连接位全部库。</summary>
    public void Invalidate(int slot, string? database = null)
    {
        lock (_gate)
        {
            var slotPrefix = slot.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|";
            foreach (var key in _schemas.Keys.Where(Matches).ToList())
            {
                _schemas.Remove(key);
            }

            foreach (var key in _columns.Keys.Where(Matches).ToList())
            {
                _columns.Remove(key);
            }

            bool Matches(string key)
            {
                if (!key.StartsWith(slotPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                if (database is null)
                {
                    return true;
                }

                var rest = key[slotPrefix.Length..];
                var slash = rest.IndexOf('|');
                var dbPart = slash < 0 ? rest : rest[..slash];
                return dbPart.Equals(database, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    private async Task<IReadOnlyList<ColumnNode>> LoadColumnsAsync(
        int slot,
        string database,
        string schema,
        string objectName,
        Func<CancellationToken, Task<IReadOnlyList<ColumnNode>>> loader,
        CancellationToken cancellationToken)
    {
        var columns = await loader(cancellationToken).ConfigureAwait(false);
        PutColumns(slot, database, schema, objectName, columns);
        return columns;
    }

    private static string SchemaKey(int slot, string database, string schema) =>
        $"{slot}|{database}|{schema}";

    private static string ObjectPrefix(int slot, string database, string schema) =>
        $"{SchemaKey(slot, database, schema)}|";

    private static string ColumnKey(int slot, string database, string schema, string objectName) =>
        $"{SchemaKey(slot, database, schema)}|{objectName}";

    private static string ObjectKey(string schema, string name) =>
        string.IsNullOrEmpty(schema) ? name : $"{schema}.{name}";

    private sealed class SchemaBucket(IReadOnlyList<CatalogObject> objects)
    {
        public IReadOnlyList<CatalogObject> Objects { get; } = objects;
    }
}
