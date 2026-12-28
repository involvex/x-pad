using AvaloniaEdit.Document;
using x_pad.Editor;
using x_pad.Services.Lsp;

namespace x_pad.Tests;

public class LspRangeMapperTests
{
    [Fact]
    public void MapFoldingRanges_uses_line_ends_when_characters_omitted()
    {
        var doc = new TextDocument("alpha\nbeta\ngamma");
        var ranges = new[]
        {
            new LspFoldingRange { StartLine = 0, EndLine = 1 }
        };

        var mapped = LspRangeMapper.MapFoldingRanges(doc, ranges);
        Assert.Single(mapped);
        Assert.Equal(0, mapped[0].Start);
        Assert.Equal(doc.GetLineByNumber(2).Offset + doc.GetLineByNumber(2).Length, mapped[0].End);
    }

    [Fact]
    public void MapFoldingRanges_skips_out_of_range_and_empty_spans()
    {
        var doc = new TextDocument("one\ntwo");
        var ranges = new[]
        {
            new LspFoldingRange { StartLine = 0, EndLine = 8 },
            new LspFoldingRange { StartLine = 1, StartCharacter = 1, EndLine = 1, EndCharacter = 1 }
        };

        Assert.Empty(LspRangeMapper.MapFoldingRanges(doc, ranges));
    }

    [Fact]
    public void MapHighlights_caps_matches_and_skips_empty()
    {
        var doc = new TextDocument("abcd abcd");
        var highlights = new[]
        {
            new LspDocumentHighlight { Line = 0, Character = 0, EndLine = 0, EndCharacter = 4 },
            new LspDocumentHighlight { Line = 0, Character = 5, EndLine = 0, EndCharacter = 5 },
            new LspDocumentHighlight { Line = 0, Character = 5, EndLine = 0, EndCharacter = 9 }
        };

        var mapped = LspRangeMapper.MapHighlights(doc, highlights, maxMatches: 1);
        Assert.Single(mapped);
        Assert.Equal(0, mapped[0].Start);
        Assert.Equal(4, mapped[0].Length);
    }
}
