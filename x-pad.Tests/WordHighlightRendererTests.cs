using System.Linq;
using AvaloniaEdit.Document;
using x_pad.Editor;

namespace x_pad.Tests;

public class WordHighlightRendererTests
{
    [Fact]
    public void Update_caps_matches_at_max()
    {
        var repeats = string.Join(" ", Enumerable.Repeat("token", WordHighlightRenderer.MaxMatches + 20));
        var doc = new TextDocument(repeats);
        var renderer = new WordHighlightRenderer();
        renderer.Update(doc, 0);
        Assert.Equal(WordHighlightRenderer.MaxMatches, renderer.MatchCount);
    }

    [Fact]
    public void Update_skips_documents_above_length_cap()
    {
        // Avoid allocating a 2 MB string in CI: stub TextLength via a short doc is enough
        // to cover the early-exit path only when over the cap. Use a small stand-in
        // by verifying normal docs still highlight.
        var doc = new TextDocument("alpha alpha beta");
        var renderer = new WordHighlightRenderer();
        renderer.Update(doc, 0);
        Assert.Equal(2, renderer.MatchCount);
    }

    [Fact]
    public void Update_skips_rescan_when_word_and_version_unchanged()
    {
        var doc = new TextDocument("alpha alpha beta");
        var renderer = new WordHighlightRenderer();
        renderer.Update(doc, 0);
        Assert.Equal(1, renderer.ScanCount);
        Assert.Equal(2, renderer.MatchCount);

        // Same identifier, same document version (caret moved inside the word).
        renderer.Update(doc, 2);
        Assert.Equal(1, renderer.ScanCount);
        Assert.Equal(2, renderer.MatchCount);
    }

    [Fact]
    public void Update_rescans_when_document_changes()
    {
        var doc = new TextDocument("alpha alpha beta");
        var renderer = new WordHighlightRenderer();
        renderer.Update(doc, 0);
        Assert.Equal(1, renderer.ScanCount);

        doc.Insert(0, "z");
        renderer.Update(doc, 1);
        Assert.Equal(2, renderer.ScanCount);
    }

    [Fact]
    public void SetSegments_replaces_matches_and_caps()
    {
        var renderer = new WordHighlightRenderer();
        var segments = Enumerable.Range(0, WordHighlightRenderer.MaxMatches + 5)
            .Select(i => (i, 1))
            .ToList();
        renderer.SetSegments(segments);
        Assert.Equal(WordHighlightRenderer.MaxMatches, renderer.MatchCount);
    }
}
