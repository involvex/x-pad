using x_pad.Editor;

namespace x_pad.Tests;

public class LspSnippetExpanderTests
{
    [Fact]
    public void Expand_selects_first_placeholder()
    {
        var expanded = LspSnippetExpander.Expand("WriteLine(${1:value})$0");
        Assert.Equal("WriteLine(value)", expanded.Text);
        Assert.Equal(10, expanded.SelectionStart);
        Assert.Equal(5, expanded.SelectionLength);
    }

    [Fact]
    public void Expand_places_caret_at_final_tabstop_when_no_other_placeholders()
    {
        var expanded = LspSnippetExpander.Expand("Console.WriteLine($0)");
        Assert.Equal("Console.WriteLine()", expanded.Text);
        Assert.Equal("Console.WriteLine(".Length, expanded.SelectionStart);
        Assert.Equal(0, expanded.SelectionLength);
    }

    [Fact]
    public void Expand_uses_first_choice_and_plain_tabstops()
    {
        var expanded = LspSnippetExpander.Expand("${1|foo,bar|}($2)");
        Assert.Equal("foo()", expanded.Text);
        Assert.Equal(0, expanded.SelectionStart);
        Assert.Equal(3, expanded.SelectionLength);
    }

    [Fact]
    public void Expand_unescapes_dollar_and_keeps_plain_text()
    {
        var expanded = LspSnippetExpander.Expand(@"cost \$5");
        Assert.Equal("cost $5", expanded.Text);
        Assert.Equal(expanded.Text.Length, expanded.SelectionStart);
        Assert.Equal(0, expanded.SelectionLength);
    }

    [Fact]
    public void Expand_empty_returns_empty()
    {
        var expanded = LspSnippetExpander.Expand("");
        Assert.Equal("", expanded.Text);
        Assert.Equal(0, expanded.SelectionStart);
        Assert.Equal(0, expanded.SelectionLength);
    }
}
