using AvaloniaEdit.Document;
using x_pad.Editor;

namespace x_pad.Tests;

public class MultiCaretControllerTests
{
    [Fact]
    public void AddCaret_collapses_duplicate_offsets()
    {
        var doc = new TextDocument("abcd");
        var carets = new MultiCaretController(doc);
        carets.SetPrimary(1, 1);
        carets.AddCaret(1);
        carets.AddCaret(3);

        Assert.Equal(2, carets.Count);
        Assert.True(carets.HasMultiple);
    }

    [Fact]
    public void AddCaret_merges_overlapping_selections()
    {
        var doc = new TextDocument("abcdef");
        var carets = new MultiCaretController(doc);
        carets.SetPrimary(0, 3);
        carets.AddCaret(2, 5);

        Assert.Equal(1, carets.Count);
        Assert.Equal(0, carets.Primary.Start);
        Assert.Equal(5, carets.Primary.End);
    }

    [Fact]
    public void TryInsert_writes_at_every_caret()
    {
        var doc = new TextDocument("aa\nbb");
        var carets = new MultiCaretController(doc);
        carets.SetPrimary(0, 0);
        carets.AddCaret(3);

        Assert.True(carets.TryInsert("x"));
        Assert.Equal("xaa\nxbb", doc.Text);
        Assert.Equal(1, carets.Carets[0].Offset);
        Assert.Equal(5, carets.Primary.Offset);
    }

    [Fact]
    public void TryInsert_replaces_each_selection()
    {
        var doc = new TextDocument("foo bar foo");
        var carets = new MultiCaretController(doc);
        carets.SetPrimary(0, 3);
        carets.AddCaret(8, 11);

        Assert.True(carets.TryInsert("baz"));
        Assert.Equal("baz bar baz", doc.Text);
    }

    [Fact]
    public void TryBackspace_deletes_before_each_caret()
    {
        var doc = new TextDocument("xaa\nxbb");
        var carets = new MultiCaretController(doc);
        carets.SetPrimary(1, 1);
        carets.AddCaret(5);

        Assert.True(carets.TryBackspace());
        Assert.Equal("aa\nbb", doc.Text);
    }

    [Fact]
    public void TryDelete_removes_char_after_each_caret()
    {
        var doc = new TextDocument("xaa\nxbb");
        var carets = new MultiCaretController(doc);
        carets.SetPrimary(0, 0);
        carets.AddCaret(4);

        Assert.True(carets.TryDelete());
        Assert.Equal("aa\nbb", doc.Text);
    }

    [Fact]
    public void TryInsertNewLine_inserts_at_every_caret()
    {
        var doc = new TextDocument("ab");
        var carets = new MultiCaretController(doc);
        carets.SetPrimary(1, 1);
        carets.AddCaret(2);

        Assert.True(carets.TryInsertNewLine("\n"));
        Assert.Equal("a\nb\n", doc.Text);
    }

    [Fact]
    public void PlaceColumnCarets_adds_caret_on_each_line()
    {
        var doc = new TextDocument("aa\nb\nccc");
        var carets = new MultiCaretController(doc);

        var count = carets.PlaceColumnCarets(startLine: 1, endLine: 3, column: 2);

        Assert.Equal(3, count);
        Assert.Equal(2, carets.Carets[0].Offset);
        Assert.Equal(4, carets.Carets[1].Offset); // short line "b" clamps to end
        Assert.Equal(7, carets.Primary.Offset);

        Assert.True(carets.TryInsert("|"));
        Assert.Equal("aa|\nb|\ncc|c", doc.Text);
    }

    [Fact]
    public void Multi_insert_is_one_undo_step()
    {
        var doc = new TextDocument("aa\nbb");
        var carets = new MultiCaretController(doc);
        carets.SetPrimary(0, 0);
        carets.AddCaret(3);

        Assert.True(carets.TryInsert("x"));
        Assert.Equal("xaa\nxbb", doc.Text);
        Assert.True(doc.UndoStack.CanUndo);

        doc.UndoStack.Undo();
        Assert.Equal("aa\nbb", doc.Text);
    }

    [Fact]
    public void CollapseToPrimary_keeps_last_caret()
    {
        var doc = new TextDocument("abcd");
        var carets = new MultiCaretController(doc);
        carets.SetPrimary(0, 0);
        carets.AddCaret(2);
        carets.CollapseToPrimary();

        Assert.Equal(1, carets.Count);
        Assert.False(carets.HasMultiple);
        Assert.Equal(2, carets.Primary.Offset);
    }

    [Fact]
    public void AddNextOccurrence_selects_the_next_match()
    {
        var doc = new TextDocument("alpha alphabet alpha");
        var carets = new MultiCaretController(doc);
        carets.SetPrimary(0, 5);

        var count = carets.AddNextOccurrence();
        Assert.Equal(2, count);
        Assert.Equal(15, carets.Primary.Start);
        Assert.Equal(5, carets.Primary.Length);
    }

    [Fact]
    public void SyncPrimary_keeps_additional_carets_when_already_primary()
    {
        var doc = new TextDocument("abcdefgh");
        var carets = new MultiCaretController(doc);
        carets.SetPrimary(0, 0);
        carets.AddCaret(5);

        carets.SyncPrimary(new MultiCaret(5, 5));

        Assert.Equal(2, carets.Count);
        Assert.Equal(5, carets.Primary.Offset);
    }

    [Fact]
    public void SyncPrimary_collapses_when_editor_moved_elsewhere()
    {
        var doc = new TextDocument("abcdefgh");
        var carets = new MultiCaretController(doc);
        carets.SetPrimary(0, 0);
        carets.AddCaret(5);

        carets.SyncPrimary(new MultiCaret(7, 7));

        Assert.Equal(1, carets.Count);
        Assert.Equal(7, carets.Primary.Offset);
    }

    [Fact]
    public void AddCaretBelow_copies_column_to_next_line()
    {
        var doc = new TextDocument("abcd\nef\nxyz");
        var carets = new MultiCaretController(doc);
        carets.SetPrimary(2, 2);

        Assert.Equal(2, carets.AddCaretBelow());
        Assert.Equal(7, carets.Primary.Offset); // "ef" clamps column 2 to line end
    }

    [Fact]
    public void AddCaretAbove_preserves_existing_carets()
    {
        var doc = new TextDocument("aa\nbb\ncc");
        var carets = new MultiCaretController(doc);
        carets.AddCaret(1);
        carets.AddCaret(7);

        Assert.Equal(3, carets.AddCaretAbove());
        Assert.Equal(4, carets.Primary.Offset);
        Assert.Contains(carets.Carets, c => c.Offset == 1);
        Assert.Contains(carets.Carets, c => c.Offset == 7);
    }

    [Fact]
    public void AddCaretBelow_preserves_existing_carets()
    {
        var doc = new TextDocument("aa\nbb\ncc");
        var carets = new MultiCaretController(doc);
        carets.AddCaret(7);
        carets.AddCaret(1);

        Assert.Equal(3, carets.AddCaretBelow());
        Assert.Equal(4, carets.Primary.Offset);
        Assert.Contains(carets.Carets, c => c.Offset == 1);
        Assert.Contains(carets.Carets, c => c.Offset == 7);
    }

    [Fact]
    public void SetPrimaryKeepingOtherCarets_moves_primary_and_keeps_others()
    {
        var doc = new TextDocument("abcdefgh");
        var carets = new MultiCaretController(doc);
        carets.SetPrimary(0, 0);
        carets.AddCaret(5);

        carets.SetPrimaryKeepingOtherCarets(new MultiCaret(7, 7));

        Assert.Equal(2, carets.Count);
        Assert.Equal(7, carets.Primary.Offset);
        Assert.Contains(carets.Carets, c => c.Offset == 0);
    }

    [Fact]
    public void PlaceColumnCarets_single_line_places_one_caret()
    {
        var doc = new TextDocument("aa\nbb\ncc");
        var carets = new MultiCaretController(doc);

        var count = carets.PlaceColumnCarets(startLine: 2, endLine: 2, column: 1);

        Assert.Equal(1, count);
        Assert.Equal(4, carets.Primary.Offset); // line 2, column 1
    }

    [Fact]
    public void PlaceColumnCarets_caps_at_max_and_clamps_negative_column()
    {
        var lines = string.Join("\n", Enumerable.Range(0, MultiCaretController.MaxColumnCarets + 20).Select(_ => "ab"));
        var doc = new TextDocument(lines);
        var carets = new MultiCaretController(doc);

        var count = carets.PlaceColumnCarets(startLine: 1, endLine: doc.LineCount, column: -4);

        Assert.Equal(MultiCaretController.MaxColumnCarets, count);
        Assert.All(carets.Carets, c => Assert.Equal(0, c.Offset - doc.GetLineByOffset(c.Offset).Offset));
    }

    [Fact]
    public void PlaceColumnCarets_swaps_reversed_line_range()
    {
        var doc = new TextDocument("aa\nbb\ncc");
        var carets = new MultiCaretController(doc);

        var count = carets.PlaceColumnCarets(startLine: 3, endLine: 1, column: 1);

        Assert.Equal(3, count);
        Assert.Equal(1, carets.Carets[0].Offset);
        Assert.Equal(7, carets.Primary.Offset);
    }

    [Fact]
    public void SetCaretsFromRanges_restores_clamped_session_carets()
    {
        var doc = new TextDocument("abcdef");
        var carets = new MultiCaretController(doc);

        var count = carets.SetCaretsFromRanges([(1, 2), (4, 99), (-3, 1)]);

        Assert.Equal(3, count);
        Assert.Contains(carets.Carets, c => c.Start == 1 && c.Length == 2);
        Assert.Contains(carets.Carets, c => c.Start == 4 && c.End == 6);
        Assert.Contains(carets.Carets, c => c.Start == 0 && c.Length == 0);
        Assert.Equal(0, carets.Primary.Start);
    }

    [Fact]
    public void TryInsert_returns_false_with_a_single_caret()
    {
        var doc = new TextDocument("ab");
        var carets = new MultiCaretController(doc);
        carets.SetPrimary(1, 1);

        Assert.False(carets.TryInsert("x"));
        Assert.Equal("ab", doc.Text);
    }
}
