using System;
using System.Collections.Generic;
using System.Linq;
using AvaloniaEdit.Document;
using AvaloniaEdit.Search;

namespace x_pad.Editor;

/// <summary>
/// Find / replace limited to a fixed document range (find in selection).
/// Uses AvaloniaEdit's public <see cref="SearchStrategyFactory"/> so match case,
/// whole word, and regex match the stock SearchPanel.
/// </summary>
public static class SelectionScopedSearch
{
    public readonly record struct Match(int StartOffset, int Length);

    public static IReadOnlyList<Match> FindAll(
        ITextSource document,
        string pattern,
        int rangeOffset,
        int rangeLength,
        bool matchCase,
        bool wholeWords,
        bool useRegex)
    {
        if (document == null || string.IsNullOrEmpty(pattern) || rangeLength <= 0)
            return Array.Empty<Match>();

        var (offset, length) = ClampRange(document.TextLength, rangeOffset, rangeLength);
        if (length <= 0)
            return Array.Empty<Match>();

        try
        {
            var strategy = CreateStrategy(pattern, matchCase, wholeWords, useRegex);
            return strategy.FindAll(document, offset, length)
                .Select(r => new Match(r.Offset, r.Length))
                .Where(m => m.StartOffset >= offset && m.StartOffset + m.Length <= offset + length)
                .ToList();
        }
        catch (SearchPatternException)
        {
            return Array.Empty<Match>();
        }
    }

    public static Match? FindNext(
        ITextSource document,
        string pattern,
        int rangeOffset,
        int rangeLength,
        int fromOffset,
        bool matchCase,
        bool wholeWords,
        bool useRegex)
    {
        var matches = FindAll(document, pattern, rangeOffset, rangeLength, matchCase, wholeWords, useRegex);
        if (matches.Count == 0)
            return null;

        foreach (var match in matches)
        {
            if (match.StartOffset >= fromOffset)
                return match;
        }

        return matches[0];
    }

    public static Match? FindPrevious(
        ITextSource document,
        string pattern,
        int rangeOffset,
        int rangeLength,
        int beforeOffset,
        bool matchCase,
        bool wholeWords,
        bool useRegex)
    {
        var matches = FindAll(document, pattern, rangeOffset, rangeLength, matchCase, wholeWords, useRegex);
        if (matches.Count == 0)
            return null;

        for (var i = matches.Count - 1; i >= 0; i--)
        {
            if (matches[i].StartOffset < beforeOffset)
                return matches[i];
        }

        return matches[^1];
    }

    public readonly record struct ReplaceAllResult(int Count, int NetDelta);

    /// <summary>
    /// Replaces every match inside the range.
    /// Applies edits from the end so offsets stay valid; wraps in one undo group.
    /// </summary>
    public static ReplaceAllResult ReplaceAll(
        TextDocument document,
        string pattern,
        string replacement,
        int rangeOffset,
        int rangeLength,
        bool matchCase,
        bool wholeWords,
        bool useRegex)
    {
        if (document == null)
            return new ReplaceAllResult(0, 0);

        var matches = FindAll(document, pattern, rangeOffset, rangeLength, matchCase, wholeWords, useRegex);
        if (matches.Count == 0)
            return new ReplaceAllResult(0, 0);

        replacement ??= string.Empty;
        ISearchStrategy strategy;
        try
        {
            strategy = CreateStrategy(pattern, matchCase, wholeWords, useRegex);
        }
        catch (SearchPatternException)
        {
            return new ReplaceAllResult(0, 0);
        }

        var netDelta = 0;
        using (document.RunUpdate())
        {
            for (var i = matches.Count - 1; i >= 0; i--)
            {
                var match = matches[i];
                var hit = strategy.FindNext(document, match.StartOffset, match.Length);
                var textToInsert = hit != null
                    ? hit.ReplaceWith(replacement)
                    : replacement;
                netDelta += textToInsert.Length - match.Length;
                document.Replace(match.StartOffset, match.Length, textToInsert);
            }
        }

        return new ReplaceAllResult(matches.Count, netDelta);
    }

    /// <summary>
    /// Replaces one match at the given offsets when it lies inside the range and
    /// matches the pattern. Returns the length delta (inserted - removed), or null if nothing was replaced.
    /// </summary>
    public static int? TryReplaceAt(
        TextDocument document,
        string pattern,
        string replacement,
        int rangeOffset,
        int rangeLength,
        int matchOffset,
        int matchLength,
        bool matchCase,
        bool wholeWords,
        bool useRegex)
    {
        if (document == null || string.IsNullOrEmpty(pattern) || matchLength < 0)
            return null;

        var (offset, length) = ClampRange(document.TextLength, rangeOffset, rangeLength);
        if (matchLength == 0 || matchOffset < offset || matchOffset + matchLength > offset + length)
            return null;

        ISearchStrategy strategy;
        try
        {
            strategy = CreateStrategy(pattern, matchCase, wholeWords, useRegex);
        }
        catch (SearchPatternException)
        {
            return null;
        }

        var hit = strategy.FindNext(document, matchOffset, Math.Max(matchLength, 1));
        if (hit == null || hit.Offset != matchOffset || hit.Length != matchLength)
            return null;

        replacement ??= string.Empty;
        var inserted = hit.ReplaceWith(replacement);
        document.Replace(matchOffset, matchLength, inserted);
        return inserted.Length - matchLength;
    }

    private static ISearchStrategy CreateStrategy(string pattern, bool matchCase, bool wholeWords, bool useRegex) =>
        SearchStrategyFactory.Create(
            pattern,
            ignoreCase: !matchCase,
            matchWholeWords: wholeWords,
            mode: useRegex ? SearchMode.RegEx : SearchMode.Normal);

    private static (int Offset, int Length) ClampRange(int textLength, int rangeOffset, int rangeLength)
    {
        if (textLength <= 0 || rangeLength <= 0)
            return (0, 0);

        var offset = Math.Clamp(rangeOffset, 0, textLength);
        var end = Math.Clamp(rangeOffset + rangeLength, 0, textLength);
        return (offset, Math.Max(0, end - offset));
    }
}
