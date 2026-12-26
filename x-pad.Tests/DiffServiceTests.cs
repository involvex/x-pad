using System;
using x_pad.Services;
using Xunit;

namespace x_pad.Tests;

public class DiffServiceTests
{
    [Fact]
    public void Compare_identical_text_has_no_changes()
    {
        var result = DiffService.Compare("alpha\nbeta\n", "alpha\nbeta\n");

        Assert.True(result.Identical);
        Assert.Equal(0, result.ChangeCount);
        Assert.Equal(2, result.Lines.Count);
        Assert.All(result.Lines, line => Assert.Equal(DiffLineKind.Equal, line.Kind));
    }

    [Fact]
    public void Compare_insert_marks_added_line()
    {
        var result = DiffService.Compare("a\nc\n", "a\nb\nc\n");

        Assert.Equal(1, result.ChangeCount);
        Assert.Contains(result.Lines, line => line.Kind == DiffLineKind.Insert && line.RightText == "b");
        Assert.Contains("+b", result.UnifiedText);
    }

    [Fact]
    public void Compare_delete_marks_removed_line()
    {
        var result = DiffService.Compare("a\nb\nc\n", "a\nc\n");

        Assert.Equal(1, result.ChangeCount);
        Assert.Contains(result.Lines, line => line.Kind == DiffLineKind.Delete && line.LeftText == "b");
        Assert.Contains("-b", result.UnifiedText);
    }

    [Fact]
    public void Compare_replace_pairs_as_change()
    {
        var result = DiffService.Compare("hello\n", "world\n");

        Assert.Equal(1, result.ChangeCount);
        var change = Assert.Single(result.Lines);
        Assert.Equal(DiffLineKind.Change, change.Kind);
        Assert.Equal("hello", change.LeftText);
        Assert.Equal("world", change.RightText);
    }

    [Fact]
    public void Compare_empty_sides()
    {
        var bothEmpty = DiffService.Compare("", "");
        Assert.True(bothEmpty.Identical);
        Assert.Empty(bothEmpty.Lines);

        var added = DiffService.Compare("", "only\n");
        Assert.Equal(DiffLineKind.Insert, Assert.Single(added.Lines).Kind);

        var removed = DiffService.Compare("only\n", "");
        Assert.Equal(DiffLineKind.Delete, Assert.Single(removed.Lines).Kind);
    }

    [Fact]
    public void Compare_trailing_newline_is_not_an_extra_line()
    {
        var withNewline = DiffService.SplitLines("a\nb\n");
        var withoutNewline = DiffService.SplitLines("a\nb");

        Assert.Equal(new[] { "a", "b" }, withNewline);
        Assert.Equal(withNewline, withoutNewline);

        var result = DiffService.Compare("a\nb\n", "a\nb");
        Assert.True(result.Identical);
    }

    [Fact]
    public void Compare_mixed_line_endings_are_equal()
    {
        var result = DiffService.Compare("a\r\nb\rc\n", "a\nb\nc\n");
        Assert.True(result.Identical);
        Assert.Equal(3, result.Lines.Count);
    }

    [Fact]
    public void SplitLines_single_newline_is_one_empty_line()
    {
        Assert.Equal(new[] { "" }, DiffService.SplitLines("\n"));
        Assert.Empty(DiffService.SplitLines(""));
    }

    [Fact]
    public void Compare_rejects_text_above_large_file_threshold()
    {
        var huge = new string('x', (int)LargeFilePolicy.ThresholdBytes + 1);
        var ex = Assert.Throws<InvalidOperationException>(() => DiffService.Compare(huge, "ok"));
        Assert.Contains("8 MB", ex.Message);
    }

    [Fact]
    public void Unified_text_includes_titles()
    {
        var result = DiffService.Compare("a\n", "b\n", "saved.txt", "buffer");
        Assert.StartsWith("--- saved.txt\n+++ buffer\n", result.UnifiedText);
        Assert.Contains("-a", result.UnifiedText);
        Assert.Contains("+b", result.UnifiedText);
    }
}
