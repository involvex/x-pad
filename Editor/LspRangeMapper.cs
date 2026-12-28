using System;
using System.Collections.Generic;
using AvaloniaEdit.Document;
using x_pad.Services.Lsp;

namespace x_pad.Editor;

/// <summary>Maps 0-based LSP ranges onto AvaloniaEdit document offsets.</summary>
public static class LspRangeMapper
{
    public static bool TryGetOffset(TextDocument document, int line0, int character0, out int offset)
    {
        offset = 0;
        if (document == null || document.LineCount == 0)
            return false;

        var line1 = line0 + 1;
        if (line1 < 1 || line1 > document.LineCount)
            return false;

        var line = document.GetLineByNumber(line1);
        var column = Math.Clamp(character0, 0, line.Length);
        offset = line.Offset + column;
        return true;
    }

    public static bool TryGetSpan(
        TextDocument document,
        int startLine0,
        int startCharacter0,
        int endLine0,
        int endCharacter0,
        out int startOffset,
        out int endOffset)
    {
        startOffset = 0;
        endOffset = 0;
        if (!TryGetOffset(document, startLine0, startCharacter0, out startOffset))
            return false;
        if (!TryGetOffset(document, endLine0, endCharacter0, out endOffset))
            return false;
        return endOffset >= startOffset;
    }

    public static IReadOnlyList<(int Start, int End)> MapFoldingRanges(
        TextDocument document,
        IReadOnlyList<LspFoldingRange> ranges)
    {
        var mapped = new List<(int Start, int End)>();
        if (document == null || ranges == null)
            return mapped;

        foreach (var range in ranges)
        {
            if (range.StartLine >= document.LineCount || range.EndLine >= document.LineCount)
                continue;

            var startChar = range.StartCharacter ?? 0;
            int endChar;
            if (range.EndCharacter is int explicitEnd)
            {
                endChar = explicitEnd;
            }
            else
            {
                var endLine = document.GetLineByNumber(range.EndLine + 1);
                endChar = endLine.Length;
            }

            if (!TryGetSpan(
                    document,
                    range.StartLine,
                    startChar,
                    range.EndLine,
                    endChar,
                    out var start,
                    out var end))
                continue;

            if (end <= start)
                continue;

            mapped.Add((start, end));
        }

        mapped.Sort((a, b) => a.Start.CompareTo(b.Start));
        return mapped;
    }

    public static IReadOnlyList<(int Start, int Length)> MapHighlights(
        TextDocument document,
        IReadOnlyList<LspDocumentHighlight> highlights,
        int maxMatches)
    {
        var mapped = new List<(int Start, int Length)>();
        if (document == null || highlights == null)
            return mapped;

        foreach (var highlight in highlights)
        {
            if (mapped.Count >= maxMatches)
                break;

            if (!TryGetSpan(
                    document,
                    highlight.Line,
                    highlight.Character,
                    highlight.EndLine,
                    highlight.EndCharacter,
                    out var start,
                    out var end))
                continue;

            var length = end - start;
            if (length <= 0)
                continue;

            mapped.Add((start, length));
        }

        return mapped;
    }

    public static bool TryMapTextRange(TextDocument document, LspTextRange range, out int start, out int end) =>
        TryGetSpan(
            document,
            range.StartLine,
            range.StartCharacter,
            range.EndLine,
            range.EndCharacter,
            out start,
            out end);
}
