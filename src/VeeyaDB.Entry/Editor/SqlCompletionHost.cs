using System.Windows.Input;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.CodeCompletion;
using ICSharpCode.AvalonEdit.Document;
using VeeyaDB.Basis;
using VeeyaDB.Core;
using VeeyaDB.Entry.ViewModels;

namespace VeeyaDB.Entry.Editor;

/// <summary>
/// 把 AvalonEdit 的按键事件接到 SQL 补全引擎。
/// </summary>
public sealed class SqlCompletionHost
{
    private readonly TextEditor _editor;
    private readonly MainViewModel _model;
    private CompletionWindow? _window;

    /// <summary>绑定编辑器与主视图模型。</summary>
    public SqlCompletionHost(TextEditor editor, MainViewModel model)
    {
        _editor = editor;
        _model = model;
        _editor.TextArea.TextEntering += OnTextEntering;
        _editor.TextArea.TextEntered += OnTextEntered;
        _editor.TextArea.PreviewKeyDown += OnPreviewKeyDown;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            _ = ShowCompletionAsync(force: true);
        }
    }

    private void OnTextEntered(object sender, TextCompositionEventArgs e)
    {
        if (e.Text.Length == 0)
        {
            return;
        }

        var ch = e.Text[0];
        if (ch == '.' || char.IsLetter(ch) || ch == '_')
        {
            _ = ShowCompletionAsync(force: false);
        }
    }

    private void OnTextEntering(object sender, TextCompositionEventArgs e)
    {
        if (_window is null || e.Text.Length == 0)
        {
            return;
        }

        if (!char.IsLetterOrDigit(e.Text[0]) && e.Text[0] != '_')
        {
            _window.CompletionList.RequestInsertion(e);
        }
    }

    private async Task ShowCompletionAsync(bool force)
    {
        var scope = _model.GetCompletionScope();
        if (scope is null)
        {
            return;
        }

        var text = _editor.Text;
        var caret = _editor.CaretOffset;
        if (SqlCompletionEngine.IsInsideStringOrComment(text, caret))
        {
            return;
        }

        var columns = BuildColumnMap(scope);
        var probe = SqlCompletionEngine.Complete(new SqlCompletionRequest
        {
            Text = text,
            Caret = caret,
            Kind = scope.Kind,
            Objects = scope.Objects,
            ColumnsByObject = columns
        });

        if (probe.MemberOf is not null && probe.ResolvedObject is not null)
        {
            await EnsureColumnsLoadedAsync(scope, BareName(probe.ResolvedObject)).ConfigureAwait(true);
            columns = BuildColumnMap(scope);
            probe = SqlCompletionEngine.Complete(new SqlCompletionRequest
            {
                Text = text,
                Caret = caret,
                Kind = scope.Kind,
                Objects = scope.Objects,
                ColumnsByObject = columns
            });
        }

        if (probe.Items.Count == 0)
        {
            _window?.Close();
            return;
        }

        if (!force && probe.Items.Count == 1
            && probe.ReplacementLength > 0
            && probe.Items[0].InsertText.Equals(text.Substring(probe.ReplacementStart, probe.ReplacementLength), StringComparison.OrdinalIgnoreCase)
            && probe.MemberOf is null)
        {
            return;
        }

        ShowWindow(probe);
    }

    private static async Task EnsureColumnsLoadedAsync(CompletionScope scope, string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
        {
            return;
        }

        if (scope.Cache.TryGetColumns(scope.Slot, scope.Database, scope.Schema, objectName, out _))
        {
            return;
        }

        try
        {
            await scope.Cache.GetOrLoadColumnsAsync(
                scope.Slot,
                scope.Database,
                scope.Schema,
                objectName,
                ct => scope.LoadColumnsAsync(objectName, ct),
                CancellationToken.None).ConfigureAwait(true);
        }
        catch
        {
            // 列加载失败时仍可提示关键字和表名。
        }
    }

    private static string BareName(string name)
    {
        var dot = name.LastIndexOf('.');
        return dot < 0 ? name : name[(dot + 1)..];
    }

    private Dictionary<string, IReadOnlyList<ColumnNode>> BuildColumnMap(CompletionScope scope)
    {
        var map = new Dictionary<string, IReadOnlyList<ColumnNode>>(StringComparer.OrdinalIgnoreCase);
        foreach (var obj in scope.Objects)
        {
            if (scope.Cache.TryGetColumns(scope.Slot, scope.Database, scope.Schema, obj.Name, out var columns))
            {
                map[obj.Name] = columns;
                if (!string.IsNullOrEmpty(obj.Schema))
                {
                    map[$"{obj.Schema}.{obj.Name}"] = columns;
                }
            }
        }

        return map;
    }

    private void ShowWindow(SqlCompletionResult result)
    {
        _window?.Close();
        _window = new CompletionWindow(_editor.TextArea)
        {
            StartOffset = result.ReplacementStart,
            EndOffset = result.ReplacementStart + result.ReplacementLength
        };

        foreach (var item in result.Items)
        {
            _window.CompletionList.CompletionData.Add(new SqlCompletionData(item));
        }

        _window.Closed += (_, _) => _window = null;
        _window.Show();
    }
}

/// <summary>
/// 当前补全所需的连接与目录上下文。
/// </summary>
public sealed class CompletionScope
{
    /// <summary>连接位编号。</summary>
    public required int Slot { get; init; }

    /// <summary>数据库种类。</summary>
    public required DatabaseKind Kind { get; init; }

    /// <summary>当前库名。</summary>
    public required string Database { get; init; }

    /// <summary>模式名；无模式时为空。</summary>
    public required string Schema { get; init; }

    /// <summary>已缓存对象。</summary>
    public required IReadOnlyList<CatalogObject> Objects { get; init; }

    /// <summary>目录缓存。</summary>
    public required SessionCatalogCache Cache { get; init; }

    /// <summary>按需加载列。</summary>
    public required Func<string, CancellationToken, Task<IReadOnlyList<ColumnNode>>> LoadColumnsAsync { get; init; }
}
