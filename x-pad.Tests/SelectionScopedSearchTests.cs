using AvaloniaEdit.Document;
using x_pad.Editor;

namespace x_pad.Tests;

public class SelectionScopedSearchTests
{
    [Fact]
    public void FindAll_returns_only_matches_inside_range()
    {
        var doc = new TextDocument("one two one two one");
        // Range covers " two one two " (offsets 3..16)
        var matches = SelectionScopedSearch.FindAll(
            doc, "one", rangeOffset: 3, rangeLength: 13,
            matchCase: false, wholeWords: false, useRegex: false);

        Assert.Single(matches);
        Assert.Equal(8, matches[0].StartOffset);
        Assert.Equal(3, matches[0].Length);
    }

    [Fact]
    public void FindAll_excludes_match_that_crosses_range_edge()
    {
        var doc = new TextDocument("xxHELLOyy");
        // Range starts in the middle of HELLO
        var matches = SelectionScopedSearch.FindAll(
            doc, "HELLO", rangeOffset: 4, rangeLength: 5,
            matchCase: true, wholeWords: false, useRegex: false);

        Assert.Empty(matches);
    }

    [Fact]
    public void FindNext_wraps_inside_range_only()
    {
        // Offsets: 0=a 1=  2=X 3=  4=b 5=  6=X 7=  8=c 9=  10=X 11=  12=d
        var doc = new TextDocument("a X b X c X d");
        // Range offsets 1..10 (" X b X c ") includes X@2 and X@6, not X@10.
        var first = SelectionScopedSearch.FindNext(
            doc, "X", 1, 9, fromOffset: 6,
            matchCase: true, wholeWords: false, useRegex: false);
        Assert.Equal(6, first!.Value.StartOffset);

        var wrapped = SelectionScopedSearch.FindNext(
            doc, "X", 1, 9, fromOffset: 8,
            matchCase: true, wholeWords: false, useRegex: false);
        Assert.Equal(2, wrapped!.Value.StartOffset);
    }

    [Fact]
    public void FindPrevious_stays_inside_range()
    {
        var doc = new TextDocument("a X b X c X d");
        var hit = SelectionScopedSearch.FindPrevious(
            doc, "X", 1, 9, beforeOffset: 7,
            matchCase: true, wholeWords: false, useRegex: false);
        Assert.Equal(6, hit!.Value.StartOffset);

        var earlier = SelectionScopedSearch.FindPrevious(
            doc, "X", 1, 9, beforeOffset: 6,
            matchCase: true, wholeWords: false, useRegex: false);
        Assert.Equal(2, earlier!.Value.StartOffset);
    }

    [Fact]
    public void ReplaceAll_does_not_touch_text_outside_range()
    {
        var doc = new TextDocument("one two one two one");
        var result = SelectionScopedSearch.ReplaceAll(
            doc, "one", "UNO", rangeOffset: 3, rangeLength: 13,
            matchCase: false, wholeWords: false, useRegex: false);

        Assert.Equal(1, result.Count);
        Assert.Equal(0, result.NetDelta);
        Assert.Equal("one two UNO two one", doc.Text);
    }

    [Fact]
    public void TryReplaceAt_adjusts_only_the_matched_span()
    {
        var doc = new TextDocument("aa hit bb hit cc");
        var delta = SelectionScopedSearch.TryReplaceAt(
            doc, "hit", "HIT",
            rangeOffset: 0, rangeLength: doc.TextLength,
            matchOffset: 3, matchLength: 3,
            matchCase: false, wholeWords: false, useRegex: false);

        Assert.Equal(0, delta);
        Assert.Equal("aa HIT bb hit cc", doc.Text);
    }

    [Fact]
    public void TryReplaceAt_returns_null_when_match_outside_range()
    {
        var doc = new TextDocument("hit outside");
        var delta = SelectionScopedSearch.TryReplaceAt(
            doc, "hit", "HIT",
            rangeOffset: 4, rangeLength: 7,
            matchOffset: 0, matchLength: 3,
            matchCase: false, wholeWords: false, useRegex: false);

        Assert.Null(delta);
        Assert.Equal("hit outside", doc.Text);
    }

    [Fact]
    public void FindAll_honors_match_case()
    {
        var doc = new TextDocument("Abc abc Abc");
        var matches = SelectionScopedSearch.FindAll(
            doc, "Abc", 0, doc.TextLength,
            matchCase: true, wholeWords: false, useRegex: false);

        Assert.Equal(2, matches.Count);
        Assert.Equal(0, matches[0].StartOffset);
        Assert.Equal(8, matches[1].StartOffset);
    }
}
