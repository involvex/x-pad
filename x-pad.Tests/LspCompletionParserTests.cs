using System.Text.Json.Nodes;
using x_pad.Services.Lsp;

namespace x_pad.Tests;

public class LspCompletionParserTests
{
    [Fact]
    public void ParseCompletion_null_or_empty_returns_empty()
    {
        Assert.Empty(LspCompletionParser.ParseCompletion(null));
        Assert.Empty(LspCompletionParser.ParseCompletion(JsonNode.Parse("""{"isIncomplete":false}""")));
    }

    [Fact]
    public void ParseCompletion_reads_array_and_completion_list()
    {
        var array = LspCompletionParser.ParseCompletion(JsonNode.Parse("""
            [
              {"label":"beta","detail":"method","kind":2},
              {"label":"alpha","insertText":"alpha()"}
            ]
            """));
        Assert.Equal(new[] { "alpha", "beta" }, array.Select(i => i.Label).ToArray());
        Assert.Equal("alpha()", array[0].InsertText);

        var list = LspCompletionParser.ParseCompletion(JsonNode.Parse("""
            {"isIncomplete":true,"items":[{"label":"gamma","sortText":"0"}]}
            """));
        Assert.Single(list);
        Assert.Equal("gamma", list[0].Label);
        Assert.Equal("0", list[0].SortText);
    }

    [Fact]
    public void ParseItem_reads_docs_snippet_textEdit_and_additional_edits()
    {
        var item = LspCompletionParser.ParseItem(JsonNode.Parse("""
            {
              "label": {"label": "WriteLine", "detail": "void"},
              "filterText": "WriteLine",
              "insertTextFormat": 2,
              "documentation": {"kind": "markdown", "value": "Writes a line"},
              "textEdit": {
                "insert": {"start": {"line": 1, "character": 8}, "end": {"line": 1, "character": 10}},
                "replace": {"start": {"line": 1, "character": 8}, "end": {"line": 1, "character": 16}},
                "newText": "WriteLine(${1:value})$0"
              },
              "additionalTextEdits": [
                {
                  "range": {"start": {"line": 0, "character": 0}, "end": {"line": 0, "character": 0}},
                  "newText": "using System;\n"
                }
              ],
              "data": {"token": 7}
            }
            """));

        Assert.NotNull(item);
        Assert.Equal("WriteLine", item!.Label);
        Assert.Equal("WriteLine", item.FilterText);
        Assert.True(item.IsSnippet);
        Assert.Equal("Writes a line", item.Documentation);
        Assert.NotNull(item.TextEdit);
        Assert.Equal(8, item.TextEdit!.StartCharacter);
        Assert.Equal(10, item.TextEdit.EndCharacter);
        Assert.Equal("WriteLine(${1:value})$0", item.TextEdit.NewText);
        Assert.Single(item.AdditionalTextEdits);
        Assert.Equal("using System;\n", item.AdditionalTextEdits[0].NewText);
        Assert.NotNull(item.Raw);
        Assert.Equal(7, item.Raw!["data"]?["token"]?.GetValue<int>());
        Assert.Equal("WriteLine(${1:value})$0", item.InsertionText);
    }

    [Fact]
    public void ParseMarkup_flattens_marked_string_arrays()
    {
        var docs = LspCompletionParser.ParseMarkup(JsonNode.Parse("""
            [{"language":"csharp","value":"void Foo()"}, "Does foo"]
            """));
        Assert.Equal("void Foo()\nDoes foo", docs);
    }

    [Fact]
    public void Merge_keeps_original_fields_when_resolve_omits_them()
    {
        var original = LspCompletionParser.ParseItem(JsonNode.Parse("""
            {"label":"Foo","detail":"int","insertText":"Foo","data":1}
            """))!;
        var resolved = LspCompletionParser.ParseItem(JsonNode.Parse("""
            {"label":"Foo","documentation":"Resolved docs","additionalTextEdits":[
              {"range":{"start":{"line":0,"character":0},"end":{"line":0,"character":0}},"newText":"// hi\n"}
            ]}
            """))!;

        var merged = LspCompletionParser.Merge(original, resolved);
        Assert.Equal("int", merged.Detail);
        Assert.Equal("Foo", merged.InsertText);
        Assert.Equal("Resolved docs", merged.Documentation);
        Assert.Single(merged.AdditionalTextEdits);
        Assert.Equal("// hi\n", merged.AdditionalTextEdits[0].NewText);
    }
}
