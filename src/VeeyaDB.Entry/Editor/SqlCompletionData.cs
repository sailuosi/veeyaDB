using System.Windows.Media;
using ICSharpCode.AvalonEdit.CodeCompletion;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;
using VeeyaDB.Core;

namespace VeeyaDB.Entry.Editor;

/// <summary>
/// AvalonEdit 补全列表项，包装 Core 的 CompletionItem。
/// </summary>
internal sealed class SqlCompletionData : ICompletionData
{
    private readonly CompletionItem _item;

    public SqlCompletionData(CompletionItem item) => _item = item;

    public ImageSource? Image => null;

    public string Text => _item.InsertText;

    public object Content => _item.DisplayText;

    public object Description => string.IsNullOrWhiteSpace(_item.Description)
        ? KindLabel(_item.Kind)
        : $"{KindLabel(_item.Kind)}  {_item.Description}";

    public double Priority => _item.Kind switch
    {
        CompletionItemKind.Column => 4,
        CompletionItemKind.Table => 3,
        CompletionItemKind.View => 2,
        CompletionItemKind.Keyword => 1,
        _ => 0
    };

    public void Complete(TextArea textArea, ISegment completionSegment, EventArgs e)
    {
        textArea.Document.Replace(completionSegment, _item.InsertText);
    }

    private static string KindLabel(CompletionItemKind kind) => kind switch
    {
        CompletionItemKind.Keyword => "关键字",
        CompletionItemKind.Table => "表",
        CompletionItemKind.View => "视图",
        CompletionItemKind.Column => "列",
        _ => string.Empty
    };
}
