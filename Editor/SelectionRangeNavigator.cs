using System;
using System.Collections.Generic;
using AvaloniaEdit.Document;

namespace x_pad.Editor;

/// <summary>
/// Expand / shrink helpers for selection ranges. Candidates are innermost-first offsets.
/// </summary>
public static class SelectionRangeNavigator
{
    public static IReadOnlyList<(int Start, int End)> LocalCandidates(TextDocument document, int caretOffset)
    {
        var list = new List<(int Start, int End)>();
        if (document == null || document.TextLength == 0)
            return list;

        caretOffset = Math.Clamp(caretOffset, 0, document.TextLength);

        var word = GetWordSpan(document, caretOffset);
        if (word != null)
            list.Add(word.Value);

        var line = document.GetLineByOffset(caretOffset);
        list.Add((line.Offset, line.Offset + line.Length));
        list.Add((0, document.TextLength));
        return DistinctIncreasing(list);
    }

    public static bool TryExpand(
        int currentStart,
        int currentEnd,
        IReadOnlyList<(int Start, int End)> candidates,
        out int nextStart,
        out int nextEnd)
    {
        nextStart = currentStart;
        nextEnd = currentEnd;
        if (candidates == null)
            return false;

        Normalize(ref currentStart, ref currentEnd);
        foreach (var candidate in candidates)
        {
            var start = candidate.Start;
            var end = candidate.End;
            Normalize(ref start, ref end);
            if (start == currentStart && end == currentEnd)
                continue;
            if (start <= currentStart && end >= currentEnd && (end - start) > (currentEnd - currentStart))
            {
                nextStart = start;
                nextEnd = end;
                return true;
            }
        }

        return false;
    }

    public static (int Start, int End)? GetWordSpan(TextDocument document, int caret)
    {
        if (document.TextLength == 0)
            return null;

        var start = caret;
        if (start > 0 && start == document.TextLength)
            start--;
        else if (start > 0 && !IsWordChar(document.GetCharAt(start)) && IsWordChar(document.GetCharAt(start - 1)))
            start--;

        while (start > 0 && IsWordChar(document.GetCharAt(start - 1)))
            start--;

        var end = start;
        while (end < document.TextLength && IsWordChar(document.GetCharAt(end)))
            end++;

        if (end <= start)
            return null;

        return (start, end);
    }

    private static IReadOnlyList<(int Start, int End)> DistinctIncreasing(List<(int Start, int End)> ranges)
    {
        var result = new List<(int Start, int End)>();
        foreach (var range in ranges)
        {
            if (range.End < range.Start)
                continue;
            if (result.Count > 0)
            {
                var prev = result[^1];
                if (range.Start == prev.Start && range.End == prev.End)
                    continue;
            }

            result.Add(range);
        }

        return result;
    }

    private static void Normalize(ref int start, ref int end)
    {
        if (end < start)
            (start, end) = (end, start);
    }

    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';
}

/// <summary>Per-editor stack of selection ranges for shrink.</summary>
public sealed class SelectionRangeHistory
{
    private readonly Stack<(int Start, int End)> _stack = new();
    private bool _suppressClear;

    public int Count => _stack.Count;

    public void Remember(int start, int end) => _stack.Push((start, end));

    public bool TryPop(out int start, out int end)
    {
        if (_stack.Count == 0)
        {
            start = 0;
            end = 0;
            return false;
        }

        (start, end) = _stack.Pop();
        return true;
    }

    public void Clear()
    {
        if (_suppressClear)
            return;
        _stack.Clear();
    }

    public void BeginApply() => _suppressClear = true;

    public void EndApply() => _suppressClear = false;
}
