using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;

namespace x_pad.Editor;

/// <summary>Independent caret/selection used by true multi-cursor editing.</summary>
public readonly record struct MultiCaret(int Anchor, int Offset)
{
    public int Start => Math.Min(Anchor, Offset);
    public int End => Math.Max(Anchor, Offset);
    public int Length => End - Start;
}

/// <summary>
/// Independent carets on a <see cref="TextDocument"/>. Typing, delete, and Enter apply to
/// every caret in one undo group. Optional <see cref="TextEditor"/> attachment draws carets
/// and keeps AvaloniaEdit's primary caret in sync.
/// </summary>
public sealed class MultiCaretController : IBackgroundRenderer
{
    public const int MaxColumnCarets = 500;

    private static readonly IBrush ActiveFill = new SolidColorBrush(Color.FromArgb(110, 80, 160, 255));
    private static readonly IBrush OtherFill = new SolidColorBrush(Color.FromArgb(70, 80, 160, 255));
    private static readonly IPen CaretPen = new Pen(new SolidColorBrush(Color.FromArgb(220, 220, 230, 255)), 1.5);

    private readonly List<MultiCaret> _carets = [];
    private TextDocument _document;
    private TextEditor? _editor;
    private bool _suppressCaret;
    private bool _editing;

    public MultiCaretController(TextDocument document)
    {
        _document = document ?? throw new ArgumentNullException(nameof(document));
    }

    public MultiCaretController(TextEditor editor)
        : this(editor.Document ?? throw new ArgumentException("Editor has no document.", nameof(editor)))
    {
        Attach(editor);
    }

    public KnownLayer Layer => KnownLayer.Selection;

    public IReadOnlyList<MultiCaret> Carets => _carets;

    public int Count => _carets.Count;

    public bool HasMultiple => _carets.Count > 1;

    public MultiCaret Primary =>
        _carets.Count == 0 ? new MultiCaret(0, 0) : _carets[^1];

    public void Attach(TextEditor editor)
    {
        _editor = editor ?? throw new ArgumentNullException(nameof(editor));
        if (editor.Document != null)
            _document = editor.Document;
    }

    public void Clear()
    {
        _carets.Clear();
        Invalidate();
    }

    /// <summary>Drop extra carets and keep the primary caret/selection.</summary>
    public void CollapseToPrimary()
    {
        if (_carets.Count == 0)
            return;

        var primary = Primary;
        _carets.Clear();
        _carets.Add(Clamp(primary));
        SyncPrimaryToEditor();
        Invalidate();
    }

    public void SetPrimary(int anchor, int offset)
    {
        _carets.Clear();
        _carets.Add(Clamp(new MultiCaret(anchor, offset)));
        SyncPrimaryToEditor();
        Invalidate();
    }

    /// <summary>
    /// Collapses the session to the editor's current caret/selection (including multiline
    /// selections) so normal editing can take over.
    /// </summary>
    public void CollapseToEditor()
    {
        if (_editor == null)
            return;

        var primary = ReadEditorPrimary();
        SetPrimary(primary.Anchor, primary.Offset);
    }

    public void SyncPrimaryFromEditor()
    {
        if (_editor == null)
            return;

        var selection = _editor.TextArea.Selection;
        if (!selection.IsEmpty && selection.SurroundingSegment is { } seg && !selection.IsMultiline)
        {
            var caret = _editor.CaretOffset;
            var anchor = caret == seg.Offset ? seg.EndOffset : seg.Offset;
            SyncPrimary(new MultiCaret(anchor, caret));
            return;
        }

        var offset = _editor.CaretOffset;
        SyncPrimary(new MultiCaret(offset, offset));
    }

    /// <summary>
    /// Makes <paramref name="target"/> the primary caret. Unlike <see cref="SetPrimary"/>,
    /// existing carets are kept when the target already is the primary, so commands such as
    /// add-caret-above/below and add-next-occurrence build on the current selection instead
    /// of collapsing it. When the target differs, the set collapses to the target; keyboard
    /// navigation instead uses <see cref="SyncPrimaryFromEditorKeepOthers"/>.
    /// </summary>
    public void SyncPrimary(MultiCaret target)
    {
        var clamped = Clamp(target);

        if (_carets.Count == 0)
        {
            _carets.Add(clamped);
            Normalize();
            SyncPrimaryToEditor();
            Invalidate();
            return;
        }

        var primary = Primary;
        if (primary.Start == clamped.Start && primary.End == clamped.End)
            return;

        _carets.Clear();
        _carets.Add(clamped);
        Normalize();
        SyncPrimaryToEditor();
        Invalidate();
    }

    public bool AddCaret(int offset) => AddCaret(offset, offset);

    public bool AddCaret(int anchor, int offset)
    {
        var caret = Clamp(new MultiCaret(anchor, offset));
        if (_carets.Count == 0)
            SyncPrimaryFromEditorIfNeeded();

        _carets.Add(caret);
        Normalize();
        SyncPrimaryToEditor();
        Invalidate();
        return HasMultiple;
    }

    public int AddCaretAbove() => AddCaretVertical(-1);

    public int AddCaretBelow() => AddCaretVertical(1);

    public int AddNextOccurrence()
    {
        EnsureOccurrenceSeed();
        var needle = GetOccurrenceNeedle();
        if (string.IsNullOrEmpty(needle))
            return _carets.Count;

        var searchFrom = _carets.Count == 0 ? 0 : Primary.End;
        var next = OccurrenceSearch.FindNext(_document, needle, searchFrom);
        if (next == null && searchFrom > 0)
            next = OccurrenceSearch.FindNext(_document, needle, 0);

        if (next == null)
            return _carets.Count;

        if (_carets.Any(c => c.Start == next.Value.Start && c.Length == next.Value.Length))
            return _carets.Count;

        _carets.Add(new MultiCaret(next.Value.Start, next.Value.Start + next.Value.Length));
        Normalize();
        SyncPrimaryToEditor();
        Invalidate();
        return _carets.Count;
    }

    public int SelectAllOccurrences()
    {
        EnsureOccurrenceSeed();
        var needle = GetOccurrenceNeedle();
        if (string.IsNullOrEmpty(needle))
            return 0;

        _carets.Clear();
        var from = 0;
        while (true)
        {
            var hit = OccurrenceSearch.FindNext(_document, needle, from);
            if (hit == null)
                break;
            _carets.Add(new MultiCaret(hit.Value.Start, hit.Value.Start + hit.Value.Length));
            from = hit.Value.Start + Math.Max(1, hit.Value.Length);
            if (from >= _document.TextLength)
                break;
        }

        Normalize();
        SyncPrimaryToEditor();
        Invalidate();
        return _carets.Count;
    }

    /// <summary>
    /// Place a caret at <paramref name="column"/> (0-based) on each line in the inclusive range.
    /// Short lines get a caret at the line end. Capped at <see cref="MaxColumnCarets"/>.
    /// </summary>
    public int PlaceColumnCarets(int startLine, int endLine, int column)
    {
        if (_document.LineCount == 0)
            return 0;

        startLine = Math.Clamp(startLine, 1, _document.LineCount);
        endLine = Math.Clamp(endLine, 1, _document.LineCount);
        if (endLine < startLine)
            (startLine, endLine) = (endLine, startLine);

        if (endLine - startLine + 1 > MaxColumnCarets)
            endLine = startLine + MaxColumnCarets - 1;

        column = Math.Max(0, column);
        _carets.Clear();
        for (var lineNumber = startLine; lineNumber <= endLine; lineNumber++)
        {
            var line = _document.GetLineByNumber(lineNumber);
            var col = Math.Min(column, line.Length);
            var offset = line.Offset + col;
            _carets.Add(new MultiCaret(offset, offset));
        }

        Normalize();
        SyncPrimaryToEditor();
        Invalidate();
        return _carets.Count;
    }

    public int SetCaretsFromRanges(IEnumerable<(int Start, int Length)> ranges)
    {
        _carets.Clear();
        foreach (var range in ranges)
        {
            var start = Math.Clamp(range.Start, 0, _document.TextLength);
            var end = Math.Clamp(range.Start + Math.Max(0, range.Length), 0, _document.TextLength);
            _carets.Add(new MultiCaret(start, end));
        }

        Normalize();
        SyncPrimaryToEditor();
        Invalidate();
        return _carets.Count;
    }

    public bool TryInsert(string text)
    {
        if (!HasMultiple || _editing || text == null)
            return false;

        ApplyEdits(_ => text);
        return true;
    }

    public bool TryBackspace()
    {
        if (!HasMultiple || _editing)
            return false;

        ApplyEdits(caret =>
        {
            if (caret.Length > 0)
                return "";
            if (caret.Offset <= 0)
                return null;
            return "";
        }, deleteLengthWhenEmpty: 1, deleteForward: false);
        return true;
    }

    public bool TryDelete()
    {
        if (!HasMultiple || _editing)
            return false;

        ApplyEdits(caret =>
        {
            if (caret.Length > 0)
                return "";
            if (caret.Offset >= _document.TextLength)
                return null;
            return "";
        }, deleteLengthWhenEmpty: 1, deleteForward: true);
        return true;
    }

    public bool TryInsertNewLine(string newLine)
    {
        if (!HasMultiple || _editing)
            return false;

        var insert = string.IsNullOrEmpty(newLine) ? "\n" : newLine;
        ApplyEdits(_ => insert);
        return true;
    }

    public void OnCaretMoved()
    {
        if (_editor == null || _suppressCaret || _carets.Count == 0)
            return;

        // Keyboard moves should move the primary caret/selection, not discard the session.
        // Pointer presses are collapsed/adopted by the view before this is called.
        SyncPrimaryFromEditorKeepOthers();
    }

    /// <summary>
    /// Moves the primary caret/selection to the editor's current caret/selection while
    /// preserving every other caret. Used for keyboard navigation.
    /// </summary>
    public void SyncPrimaryFromEditorKeepOthers()
    {
        if (_editor == null)
            return;

        if (_carets.Count == 0)
        {
            SyncPrimaryFromEditor();
            return;
        }

        SetPrimaryKeepingOtherCarets(ReadEditorPrimary());
    }

    private MultiCaret ReadEditorPrimary()
    {
        var selection = _editor!.TextArea.Selection;
        var segments = selection.Segments?.ToList();
        if (!selection.IsEmpty && segments is { Count: 1 } && segments[0] is { } seg)
        {
            var caret = _editor.CaretOffset;
            var anchor = caret == seg.StartOffset ? seg.EndOffset : seg.StartOffset;
            return new MultiCaret(anchor, caret);
        }

        return new MultiCaret(_editor.CaretOffset, _editor.CaretOffset);
    }

    /// <summary>
    /// Replaces the primary caret/selection with <paramref name="primary"/>, keeping the other carets.
    /// </summary>
    public void SetPrimaryKeepingOtherCarets(MultiCaret primary)
    {
        if (_carets.Count == 0)
        {
            _carets.Add(Clamp(primary));
            return;
        }

        _carets[^1] = Clamp(primary);
        Normalize();
        SyncPrimaryToEditor();
        Invalidate();
    }

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        if (_carets.Count == 0 || !textView.VisualLinesValid)
            return;

        var document = textView.Document;
        if (document == null)
            return;

        for (var i = 0; i < _carets.Count; i++)
        {
            var caret = _carets[i];
            var isPrimary = i == _carets.Count - 1;
            if (caret.Length > 0)
            {
                var brush = isPrimary ? ActiveFill : OtherFill;
                var segment = new TextSegment { StartOffset = caret.Start, Length = caret.Length };
                foreach (var rect in BackgroundGeometryBuilder.GetRectsForSegment(textView, segment))
                    drawingContext.FillRectangle(brush, rect);
            }
            else if (!isPrimary)
            {
                DrawCaretBar(textView, drawingContext, caret.Offset);
            }
        }
    }

    private int AddCaretVertical(int direction)
    {
        SyncPrimaryFromEditorIfNeeded();
        if (_carets.Count == 0)
            return 0;

        var primary = Primary;
        DocumentLine line;
        try
        {
            line = _document.GetLineByOffset(primary.Offset);
        }
        catch (ArgumentOutOfRangeException)
        {
            return _carets.Count;
        }

        var targetNumber = line.LineNumber + direction;
        if (targetNumber < 1 || targetNumber > _document.LineCount)
            return _carets.Count;

        var column = primary.Offset - line.Offset;
        var target = _document.GetLineByNumber(targetNumber);
        var offset = target.Offset + Math.Min(column, target.Length);
        AddCaret(offset);
        return _carets.Count;
    }

    private void EnsureOccurrenceSeed()
    {
        if (_carets.Count > 0)
            return;

        SyncPrimaryFromEditorIfNeeded();
        if (_carets.Count == 0)
            return;

        var primary = Primary;
        if (primary.Length > 0)
            return;

        var word = GetWordAtCaret(primary.Offset);
        if (word == null)
            return;

        _carets.Clear();
        _carets.Add(new MultiCaret(word.Value.Start, word.Value.Start + word.Value.Length));
    }

    private string? GetOccurrenceNeedle()
    {
        if (_carets.Count == 0)
            return null;

        var primary = Primary;
        if (primary.Length <= 0)
            return null;

        return _document.GetText(primary.Start, primary.Length);
    }

    private void ApplyEdits(
        Func<MultiCaret, string?> insertSelector,
        int deleteLengthWhenEmpty = 0,
        bool deleteForward = false)
    {
        Normalize();
        if (_carets.Count == 0)
            return;

        var original = _carets.ToList();
        var edits = new List<(int Index, int Start, int Length, string Insert)>(original.Count);
        for (var i = 0; i < original.Count; i++)
        {
            var caret = original[i];
            var insert = insertSelector(caret);
            if (insert == null)
            {
                edits.Add((i, caret.Start, 0, ""));
                continue;
            }

            if (caret.Length > 0)
            {
                edits.Add((i, caret.Start, caret.Length, insert));
                continue;
            }

            if (deleteLengthWhenEmpty <= 0)
            {
                edits.Add((i, caret.Offset, 0, insert));
                continue;
            }

            if (deleteForward)
            {
                var length = Math.Min(deleteLengthWhenEmpty, _document.TextLength - caret.Offset);
                edits.Add((i, caret.Offset, Math.Max(0, length), insert));
            }
            else
            {
                var start = Math.Max(0, caret.Offset - deleteLengthWhenEmpty);
                edits.Add((i, start, caret.Offset - start, insert));
            }
        }

        _editing = true;
        try
        {
            _document.UndoStack.StartUndoGroup();
            try
            {
                using (_document.RunUpdate())
                {
                    foreach (var edit in edits.OrderByDescending(e => e.Start).ThenByDescending(e => e.Index))
                    {
                        if (edit.Length == 0 && edit.Insert.Length == 0)
                            continue;
                        _document.Replace(edit.Start, edit.Length, edit.Insert);
                    }
                }
            }
            finally
            {
                _document.UndoStack.EndUndoGroup();
            }

            var rebuilt = new MultiCaret[original.Count];
            var shift = 0;
            foreach (var edit in edits.OrderBy(e => e.Start).ThenBy(e => e.Index))
            {
                var newOffset = edit.Start + shift + edit.Insert.Length;
                rebuilt[edit.Index] = new MultiCaret(newOffset, newOffset);
                shift += edit.Insert.Length - edit.Length;
            }

            _carets.Clear();
            _carets.AddRange(rebuilt);
            Normalize();
            SyncPrimaryToEditor();
            Invalidate();
        }
        finally
        {
            _editing = false;
        }
    }

    private void Normalize()
    {
        if (_carets.Count == 0)
            return;

        var primary = Clamp(Primary);
        var ordered = _carets
            .Select(Clamp)
            .OrderBy(c => c.Start)
            .ThenBy(c => c.End)
            .ToList();

        var merged = new List<MultiCaret>();
        foreach (var caret in ordered)
        {
            if (merged.Count == 0)
            {
                merged.Add(caret);
                continue;
            }

            var last = merged[^1];
            var overlaps = caret.Start < last.End ||
                           (caret.Length == 0 && last.Length == 0 && caret.Start == last.Start) ||
                           (caret.Length == 0 && caret.Start == last.End) ||
                           (last.Length == 0 && last.Start == caret.Start);
            if (!overlaps)
            {
                merged.Add(caret);
                continue;
            }

            var start = Math.Min(last.Start, caret.Start);
            var end = Math.Max(last.End, caret.End);
            merged[^1] = new MultiCaret(start, end);
        }

        _carets.Clear();
        _carets.AddRange(merged);

        var primaryIndex = _carets.FindIndex(c =>
            primary.Offset >= c.Start && primary.Offset <= c.End);
        if (primaryIndex < 0)
            primaryIndex = _carets.Count - 1;
        if (primaryIndex >= 0 && primaryIndex != _carets.Count - 1)
        {
            var keep = _carets[primaryIndex];
            _carets.RemoveAt(primaryIndex);
            _carets.Add(keep);
        }
    }

    private MultiCaret Clamp(MultiCaret caret)
    {
        var anchor = Math.Clamp(caret.Anchor, 0, _document.TextLength);
        var offset = Math.Clamp(caret.Offset, 0, _document.TextLength);
        return new MultiCaret(anchor, offset);
    }

    private void SyncPrimaryFromEditorIfNeeded()
    {
        if (_carets.Count > 0)
            return;
        if (_editor != null)
            SyncPrimaryFromEditor();
    }

    private void SyncPrimaryToEditor()
    {
        if (_editor == null || _carets.Count == 0)
            return;

        var primary = Primary;
        _suppressCaret = true;
        try
        {
            if (primary.Length == 0)
            {
                _editor.TextArea.ClearSelection();
                _editor.CaretOffset = primary.Offset;
            }
            else if (primary.Offset >= primary.Anchor)
            {
                _editor.Select(primary.Anchor, primary.Length);
                _editor.CaretOffset = primary.Offset;
            }
            else
            {
                _editor.Select(primary.Offset, primary.Length);
                _editor.CaretOffset = primary.Offset;
            }

            _editor.TextArea.Caret.BringCaretToView();
        }
        finally
        {
            _suppressCaret = false;
        }
    }

    private void Invalidate() =>
        _editor?.TextArea.TextView.InvalidateLayer(KnownLayer.Selection);

    private void DrawCaretBar(TextView textView, DrawingContext drawingContext, int offset)
    {
        if (offset < 0 || offset > textView.Document.TextLength)
            return;

        TextLocation location;
        try
        {
            location = textView.Document.GetLocation(offset);
        }
        catch (ArgumentOutOfRangeException)
        {
            return;
        }

        var top = textView.GetVisualPosition(new TextViewPosition(location), VisualYPosition.LineTop);
        var bottom = textView.GetVisualPosition(new TextViewPosition(location), VisualYPosition.LineBottom);
        drawingContext.DrawLine(CaretPen, top, bottom);
    }

    private (int Start, int Length)? GetWordAtCaret(int caret)
    {
        if (_document.TextLength == 0)
            return null;

        caret = Math.Clamp(caret, 0, _document.TextLength);
        var start = caret;
        while (start > 0 && OccurrenceSearch.IsWordChar(_document.GetCharAt(start - 1)))
            start--;

        var end = caret;
        while (end < _document.TextLength && OccurrenceSearch.IsWordChar(_document.GetCharAt(end)))
            end++;

        if (end <= start)
            return null;

        return (start, end - start);
    }
}
