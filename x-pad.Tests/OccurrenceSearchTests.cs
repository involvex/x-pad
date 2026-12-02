using x_pad.Editor;

namespace x_pad.Tests;

public class OccurrenceSearchTests
{
    [Fact]
    public void FindNext_skips_identifier_inside_longer_word()
    {
        const string text = "alpha alphabet alpha";
        var first = OccurrenceSearch.FindNext(text, "alpha", 0);
        Assert.Equal((0, 5), first);

        var second = OccurrenceSearch.FindNext(text, "alpha", first!.Value.Start + 1);
        Assert.Equal((15, 5), second);
    }

    [Fact]
    public void FindNext_matches_plain_substring_when_not_identifier()
    {
        var hit = OccurrenceSearch.FindNext("a::b::c", "::", 0);
        Assert.Equal((1, 2), hit);
    }

    [Fact]
    public void FindPrevious_returns_prior_match()
    {
        const string text = "alpha alphabet alpha";
        var hit = OccurrenceSearch.FindPrevious(text, "alpha", 15);
        Assert.Equal((0, 5), hit);
    }

    [Fact]
    public void FindPrevious_skips_identifier_inside_longer_word()
    {
        const string text = "alpha alphabet alpha";
        // Before the final "alpha" (offset 15), skip "alphabet" and land on the first "alpha".
        var hit = OccurrenceSearch.FindPrevious(text, "alpha", 15);
        Assert.Equal((0, 5), hit);

        var fromEnd = OccurrenceSearch.FindPrevious(text, "alpha", text.Length);
        Assert.Equal((15, 5), fromEnd);
    }

    [Fact]
    public void FindPrevious_matches_plain_substring_when_not_identifier()
    {
        var hit = OccurrenceSearch.FindPrevious("a::b::c", "::", 5);
        Assert.Equal((1, 2), hit);
    }
}
