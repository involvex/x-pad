using System.Text.Json.Nodes;
using x_pad.Services.Lsp;

namespace x_pad.Tests;

public class LspEditorRangeParserTests
{
    [Fact]
    public void FoldingRange_parses_lines_and_optional_characters()
    {
        var json = JsonNode.Parse("""
            [
              {"startLine":1,"endLine":4,"kind":"region"},
              {"startLine":6,"startCharacter":2,"endLine":6,"endCharacter":8},
              {"startLine":9,"endLine":3},
              {"startLine":10}
            ]
            """);

        var ranges = LspFoldingRangeParser.Parse(json);
        Assert.Equal(2, ranges.Count);
        Assert.Equal(1, ranges[0].StartLine);
        Assert.Equal(4, ranges[0].EndLine);
        Assert.Equal("region", ranges[0].Kind);
        Assert.Equal(2, ranges[1].StartCharacter);
        Assert.Equal(8, ranges[1].EndCharacter);
    }

    [Fact]
    public void FoldingRange_null_or_non_array_returns_empty()
    {
        Assert.Empty(LspFoldingRangeParser.Parse(null));
        Assert.Empty(LspFoldingRangeParser.Parse(JsonNode.Parse("""{"startLine":0,"endLine":1}""")));
    }

    [Fact]
    public void DocumentHighlight_parses_range_and_kind()
    {
        var json = JsonNode.Parse("""
            [
              {"range":{"start":{"line":0,"character":1},"end":{"line":0,"character":4}},"kind":2},
              {"range":{"start":{"line":2,"character":0},"end":{"line":2,"character":3}}},
              {"kind":3}
            ]
            """);

        var highlights = LspDocumentHighlightParser.Parse(json);
        Assert.Equal(2, highlights.Count);
        Assert.Equal(2, highlights[0].Kind);
        Assert.Equal(1, highlights[0].Character);
        Assert.Equal(1, highlights[1].Kind);
        Assert.Equal(2, highlights[1].Line);
    }

    [Fact]
    public void SelectionRange_flattens_parent_chain_innermost_first()
    {
        var json = JsonNode.Parse("""
            [
              {
                "range":{"start":{"line":1,"character":4},"end":{"line":1,"character":7}},
                "parent":{
                  "range":{"start":{"line":1,"character":0},"end":{"line":1,"character":12}},
                  "parent":{
                    "range":{"start":{"line":0,"character":0},"end":{"line":3,"character":1}}
                  }
                }
              }
            ]
            """);

        var ranges = LspSelectionRangeParser.Parse(json);
        Assert.Equal(3, ranges.Count);
        Assert.Equal(4, ranges[0].StartCharacter);
        Assert.Equal(0, ranges[1].StartCharacter);
        Assert.Equal(0, ranges[2].StartLine);
        Assert.Equal(3, ranges[2].EndLine);
    }

    [Fact]
    public void SelectionRange_skips_inverted_ranges()
    {
        var json = JsonNode.Parse("""
            [{"range":{"start":{"line":2,"character":4},"end":{"line":1,"character":0}}}]
            """);
        Assert.Empty(LspSelectionRangeParser.Parse(json));
    }
}
