using System;
using Avalonia.Media;
using AvaloniaEdit.CodeCompletion;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using x_pad.Services.Lsp;

namespace x_pad.Editor;

/// <summary>AvaloniaEdit completion row backed by an LSP item.</summary>
public sealed class LspCompletionData : ICompletionData
{
    public LspCompletionData(LspCompletionItem item)
    {
        Item = item;
    }

    public LspCompletionItem Item { get; private set; }

    public IImage? Image => null;
    public string Text => Item.FilterText ?? Item.Label;
    public object Content => Item.Label;
    public object Description =>
        Item.Documentation ?? Item.Detail ?? Item.Label;
    public double Priority { get; init; }

    public void ApplyResolved(LspCompletionItem resolved)
    {
        Item = LspCompletionParser.Merge(Item, resolved);
    }

    public void Complete(TextArea textArea, ISegment completionSegment, EventArgs insertionRequestEventArgs)
    {
        var document = textArea.Document;
        var result = LspCompletionInsert.Apply(document, textArea.Caret.Offset, Item);
        if (!result.Applied)
            return;

        textArea.Caret.Offset = result.SelectionStart + result.SelectionLength;
        if (result.SelectionLength > 0)
            textArea.Selection = Selection.Create(textArea, result.SelectionStart, result.SelectionStart + result.SelectionLength);
        else
            textArea.ClearSelection();
    }
}
