using System;
using System.Collections.Generic;
using AvaloniaEdit.Document;
using x_pad.Services.Lsp;

namespace x_pad.Editor;

public readonly record struct LspCompletionApplyResult(
    bool Applied,
    int SelectionStart,
    int SelectionLength);

/// <summary>Applies an LSP completion item (textEdit, snippet, additionalTextEdits) to a document.</summary>
public static class LspCompletionInsert
{
    public static LspCompletionApplyResult Apply(
        TextDocument document,
        int caretOffset,
        LspCompletionItem item)
    {
        if (document == null || item == null)
            return default;

        caretOffset = Math.Clamp(caretOffset, 0, document.TextLength);

        int start;
        int end;
        if (item.TextEdit != null)
        {
            if (!TryRange(document, item.TextEdit, out start, out end))
                return default;
        }
        else
        {
            end = caretOffset;
            start = ExpandPrefix(document, caretOffset);
        }

        var raw = item.TextEdit?.NewText ?? item.InsertionText;
        var expansion = item.IsSnippet
            ? LspSnippetExpander.Expand(raw)
            : new LspSnippetExpansion(raw ?? "", (raw ?? "").Length, 0);

        var additional = SnapshotAdditional(document, item.AdditionalTextEdits, start, end);

        document.Replace(start, Math.Max(0, end - start), expansion.Text);

        var selectionStart = start + expansion.SelectionStart;
        var selectionLength = expansion.SelectionLength;
        var delta = expansion.Text.Length - Math.Max(0, end - start);

        if (additional != null)
            ApplyAdditional(document, additional, end, delta, ref selectionStart);

        return new LspCompletionApplyResult(true, selectionStart, selectionLength);
    }

    public static int ExpandPrefix(TextDocument document, int caretOffset)
    {
        var start = Math.Clamp(caretOffset, 0, document.TextLength);
        while (start > 0)
        {
            var c = document.GetCharAt(start - 1);
            if (!char.IsLetterOrDigit(c) && c != '_')
                break;
            start--;
        }

        return start;
    }

    private static List<(int Start, int End, string Text)>? SnapshotAdditional(
        TextDocument document,
        IReadOnlyList<LspTextEdit> edits,
        int primaryStart,
        int primaryEnd)
    {
        if (edits.Count == 0)
            return [];

        var snapshot = new List<(int Start, int End, string Text)>(edits.Count);
        foreach (var edit in edits)
        {
            if (!TryRange(document, edit, out var start, out var end))
                return null;
            if (RangesOverlap(start, end, primaryStart, primaryEnd))
                return null;
            snapshot.Add((start, end, edit.NewText ?? ""));
        }

        snapshot.Sort((a, b) => b.Start.CompareTo(a.Start));
        return snapshot;
    }

    private static void ApplyAdditional(
        TextDocument document,
        List<(int Start, int End, string Text)> additional,
        int primaryEnd,
        int primaryDelta,
        ref int selectionStart)
    {
        foreach (var edit in additional)
        {
            var start = edit.Start;
            var end = edit.End;
            if (start >= primaryEnd)
            {
                start += primaryDelta;
                end += primaryDelta;
            }

            if (start < 0 || end < start || end > document.TextLength)
                return;

            document.Replace(start, end - start, edit.Text);
            var extraDelta = edit.Text.Length - (end - start);
            if (start <= selectionStart)
                selectionStart += extraDelta;
        }
    }

    private static bool TryRange(TextDocument document, LspTextEdit edit, out int start, out int end)
    {
        start = 0;
        end = 0;
        try
        {
            start = OffsetAt(document, edit.StartLine, edit.StartCharacter);
            end = OffsetAt(document, edit.EndLine, edit.EndCharacter);
            return end >= start;
        }
        catch
        {
            return false;
        }
    }

    private static bool RangesOverlap(int aStart, int aEnd, int bStart, int bEnd) =>
        aStart < bEnd && bStart < aEnd;

    internal static int OffsetAt(TextDocument document, int line0, int character0)
    {
        var lineNumber = Math.Clamp(line0 + 1, 1, document.LineCount);
        var line = document.GetLineByNumber(lineNumber);
        var col = Math.Clamp(character0, 0, line.Length);
        return line.Offset + col;
    }
}
