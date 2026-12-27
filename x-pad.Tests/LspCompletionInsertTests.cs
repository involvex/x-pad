using AvaloniaEdit.Document;
using x_pad.Editor;
using x_pad.Services.Lsp;

namespace x_pad.Tests;

public class LspCompletionInsertTests
{
    [Fact]
    public void Apply_expands_typed_prefix_when_textEdit_missing()
    {
        var doc = new TextDocument("al");
        var result = LspCompletionInsert.Apply(doc, caretOffset: 2, new LspCompletionItem
        {
            Label = "alphabet",
            InsertText = "alphabet"
        });

        Assert.True(result.Applied);
        Assert.Equal("alphabet", doc.Text);
        Assert.Equal(8, result.SelectionStart);
        Assert.Equal(0, result.SelectionLength);
    }

    [Fact]
    public void Apply_honors_textEdit_range()
    {
        var doc = new TextDocument("Console.Wr");
        var result = LspCompletionInsert.Apply(doc, caretOffset: 10, new LspCompletionItem
        {
            Label = "WriteLine",
            TextEdit = new LspTextEdit
            {
                StartLine = 0,
                StartCharacter = 8,
                EndLine = 0,
                EndCharacter = 10,
                NewText = "WriteLine"
            }
        });

        Assert.True(result.Applied);
        Assert.Equal("Console.WriteLine", doc.Text);
    }

    [Fact]
    public void Apply_expands_snippet_and_selects_first_placeholder()
    {
        var doc = new TextDocument("Wr");
        var result = LspCompletionInsert.Apply(doc, caretOffset: 2, new LspCompletionItem
        {
            Label = "WriteLine",
            InsertText = "WriteLine(${1:value})$0",
            InsertTextFormat = LspCompletionParser.InsertTextFormatSnippet
        });

        Assert.True(result.Applied);
        Assert.Equal("WriteLine(value)", doc.Text);
        Assert.Equal(10, result.SelectionStart);
        Assert.Equal(5, result.SelectionLength);
    }

    [Fact]
    public void Apply_inserts_additional_edits_before_primary()
    {
        var doc = new TextDocument("Wr");
        var result = LspCompletionInsert.Apply(doc, caretOffset: 2, new LspCompletionItem
        {
            Label = "WriteLine",
            InsertText = "WriteLine",
            AdditionalTextEdits =
            [
                new LspTextEdit
                {
                    StartLine = 0,
                    StartCharacter = 0,
                    EndLine = 0,
                    EndCharacter = 0,
                    NewText = "using System;\n"
                }
            ]
        });

        Assert.True(result.Applied);
        Assert.Equal("using System;\nWriteLine", doc.Text);
        Assert.Equal("using System;\nWriteLine".Length, result.SelectionStart);
    }

    [Fact]
    public void Apply_skips_overlapping_additional_edits()
    {
        var doc = new TextDocument("al");
        var result = LspCompletionInsert.Apply(doc, caretOffset: 2, new LspCompletionItem
        {
            Label = "alpha",
            InsertText = "alpha",
            AdditionalTextEdits =
            [
                new LspTextEdit
                {
                    StartLine = 0,
                    StartCharacter = 0,
                    EndLine = 0,
                    EndCharacter = 2,
                    NewText = "xx"
                }
            ]
        });

        Assert.True(result.Applied);
        Assert.Equal("alpha", doc.Text);
    }
}
