using AvaloniaEdit.Document;
using x_pad.Editor;

namespace x_pad.Tests;

public class SelectionRangeNavigatorTests
{
    [Fact]
    public void LocalCandidates_are_word_then_line_then_document()
    {
        var doc = new TextDocument("hello world\nnext");
        var candidates = SelectionRangeNavigator.LocalCandidates(doc, 1);
        Assert.Equal(3, candidates.Count);
        Assert.Equal((0, 5), candidates[0]);
        Assert.Equal((0, 11), candidates[1]);
        Assert.Equal((0, doc.TextLength), candidates[2]);
    }

    [Fact]
    public void TryExpand_picks_next_strictly_larger_containing_range()
    {
        var candidates = new (int Start, int End)[] { (0, 5), (0, 11), (0, 16) };
        Assert.True(SelectionRangeNavigator.TryExpand(0, 0, candidates, out var start, out var end));
        Assert.Equal(0, start);
        Assert.Equal(5, end);

        Assert.True(SelectionRangeNavigator.TryExpand(0, 5, candidates, out start, out end));
        Assert.Equal(0, start);
        Assert.Equal(11, end);
    }

    [Fact]
    public void History_shrink_pops_previous_range()
    {
        var history = new SelectionRangeHistory();
        history.Remember(1, 1);
        history.Remember(0, 5);
        Assert.True(history.TryPop(out var start, out var end));
        Assert.Equal(0, start);
        Assert.Equal(5, end);
        Assert.True(history.TryPop(out start, out end));
        Assert.Equal(1, start);
        Assert.Equal(1, end);
        Assert.False(history.TryPop(out _, out _));
    }

    [Fact]
    public void History_clear_is_suppressed_while_applying()
    {
        var history = new SelectionRangeHistory();
        history.Remember(0, 2);
        history.BeginApply();
        history.Clear();
        history.EndApply();
        Assert.Equal(1, history.Count);
        history.Clear();
        Assert.Equal(0, history.Count);
    }
}
