using System.Linq;
using System.Text.Json.Nodes;
using AvaloniaEdit.Document;
using x_pad.Services.Lsp;

namespace x_pad.Tests;

public class LspCodeActionParserTests
{
    [Fact]
    public void ParseCodeActions_prefers_isPreferred_and_keeps_edit()
    {
        var json = JsonNode.Parse("""
            [
              {"title":"Other","edit":{"changes":{"file:///a.ts":[{"range":{"start":{"line":0,"character":0},"end":{"line":0,"character":1}},"newText":"x"}]}}},
              {"title":"Fix it","isPreferred":true,"kind":"quickfix","edit":{"changes":{"file:///a.ts":[{"range":{"start":{"line":0,"character":0},"end":{"line":0,"character":3}},"newText":"bar"}]}}}
            ]
            """);

        var actions = LspCodeActionParser.ParseCodeActions(json);
        Assert.Equal(2, actions.Count);
        Assert.Equal("Fix it", actions[0].Title);
        Assert.True(actions[0].IsPreferred);
        Assert.NotNull(actions[0].Edit);
        Assert.Single(actions[0].Edit!.DocumentEdits);
    }

    [Fact]
    public void ParseWorkspaceEdit_documentChanges_and_changes()
    {
        var json = JsonNode.Parse("""
            {
              "documentChanges":[
                {"textDocument":{"uri":"file:///C:/src/a.ts","version":1},"edits":[{"range":{"start":{"line":1,"character":0},"end":{"line":1,"character":3}},"newText":"baz"}]}
              ],
              "changes":{
                "file:///C:/src/b.ts":[{"range":{"start":{"line":0,"character":0},"end":{"line":0,"character":0}},"newText":"//\n"}]
              }
            }
            """);

        var edit = LspCodeActionParser.ParseWorkspaceEdit(json);
        Assert.NotNull(edit);
        Assert.Equal(2, edit!.DocumentEdits.Count);
        Assert.Empty(edit.ResourceOperations);
    }

    [Fact]
    public void ParseWorkspaceEdit_resource_operations_preserve_order()
    {
        var json = JsonNode.Parse("""
            {
              "documentChanges":[
                {"kind":"create","uri":"file:///C:/src/new.ts","options":{"overwrite":true}},
                {"textDocument":{"uri":"file:///C:/src/new.ts","version":null},"edits":[{"range":{"start":{"line":0,"character":0},"end":{"line":0,"character":0}},"newText":"export {}\n"}]},
                {"kind":"rename","oldUri":"file:///C:/src/old.ts","newUri":"file:///C:/src/renamed.ts","options":{"ignoreIfExists":true}},
                {"kind":"delete","uri":"file:///C:/src/gone.ts","options":{"recursive":true,"ignoreIfNotExists":true}}
              ]
            }
            """);

        var edit = LspCodeActionParser.ParseWorkspaceEdit(json);
        Assert.NotNull(edit);
        Assert.Single(edit!.DocumentEdits);
        Assert.Equal("file:///C:/src/new.ts", edit.DocumentEdits[0].Uri);
        Assert.Equal(3, edit.ResourceOperations.Count);

        Assert.Equal(LspResourceOperationKind.Create, edit.ResourceOperations[0].Kind);
        Assert.Equal("file:///C:/src/new.ts", edit.ResourceOperations[0].Uri);
        Assert.True(edit.ResourceOperations[0].Overwrite);

        Assert.Equal(LspResourceOperationKind.Rename, edit.ResourceOperations[1].Kind);
        Assert.Equal("file:///C:/src/old.ts", edit.ResourceOperations[1].OldUri);
        Assert.Equal("file:///C:/src/renamed.ts", edit.ResourceOperations[1].NewUri);
        Assert.True(edit.ResourceOperations[1].IgnoreIfExists);

        Assert.Equal(LspResourceOperationKind.Delete, edit.ResourceOperations[2].Kind);
        Assert.Equal("file:///C:/src/gone.ts", edit.ResourceOperations[2].Uri);
        Assert.True(edit.ResourceOperations[2].Recursive);
        Assert.True(edit.ResourceOperations[2].IgnoreIfNotExists);
    }

    [Fact]
    public void ParseWorkspaceEdit_resource_only_returns_edit()
    {
        var json = JsonNode.Parse("""
            {
              "documentChanges":[
                {"kind":"delete","uri":"file:///C:/src/gone.ts"}
              ]
            }
            """);

        var edit = LspCodeActionParser.ParseWorkspaceEdit(json);
        Assert.NotNull(edit);
        Assert.Empty(edit!.DocumentEdits);
        Assert.Single(edit.ResourceOperations);
        Assert.Equal(LspResourceOperationKind.Delete, edit.ResourceOperations[0].Kind);
    }

    [Fact]
    public void ApplyToDocument_applies_from_end_so_offsets_stay_valid()
    {
        var document = new TextDocument("foo bar foo");
        var edits = new[]
        {
            new LspTextEdit { StartLine = 0, StartCharacter = 8, EndLine = 0, EndCharacter = 11, NewText = "baz" },
            new LspTextEdit { StartLine = 0, StartCharacter = 0, EndLine = 0, EndCharacter = 3, NewText = "qux" }
        };

        // Newest-first order as applier expects
        LspWorkspaceEditApplier.ApplyToDocument(document, edits);
        Assert.Equal("qux bar baz", document.Text);
    }

    [Fact]
    public void ParseTextEdits_formatting_array_and_null()
    {
        Assert.Empty(LspCodeActionParser.ParseTextEdits(null)!);
        Assert.Null(LspCodeActionParser.ParseTextEdits(JsonNode.Parse("""{"not":"array"}""")));

        var edits = LspCodeActionParser.ParseTextEdits(JsonNode.Parse("""
            [
              {"range":{"start":{"line":0,"character":0},"end":{"line":0,"character":3}},"newText":"qux"},
              {"range":{"start":{"line":1,"character":0},"end":{"line":1,"character":1}},"newText":"  "}
            ]
            """));
        Assert.NotNull(edits);
        Assert.Equal(2, edits!.Count);
        Assert.Equal("qux", edits[0].NewText);
        Assert.Equal(1, edits[1].StartLine);
        Assert.Equal("  ", edits[1].NewText);
    }

    [Fact]
    public void ParseTextEdits_then_ApplyToDocument_formats_buffer()
    {
        var edits = LspCodeActionParser.ParseTextEdits(JsonNode.Parse("""
            [
              {"range":{"start":{"line":0,"character":0},"end":{"line":0,"character":7}},"newText":"x = 1;\n"}
            ]
            """));
        Assert.NotNull(edits);
        Assert.Single(edits!);

        var document = new TextDocument("x=1;");
        var ordered = edits
            .OrderByDescending(e => e.StartLine)
            .ThenByDescending(e => e.StartCharacter)
            .ToList();
        LspWorkspaceEditApplier.ApplyToDocument(document, ordered);
        Assert.Equal("x = 1;\n", document.Text);
    }

    [Fact]
    public void ParseCodeActions_marks_command_only()
    {
        var json = JsonNode.Parse("""
            [{"title":"Organize Imports","command":{"title":"Organize Imports","command":"editor.action.organizeImports","arguments":[{"uri":"file:///a.ts"}]}}]
            """);
        var actions = LspCodeActionParser.ParseCodeActions(json);
        Assert.Single(actions);
        Assert.True(actions[0].HasCommandOnly);
        Assert.Null(actions[0].Edit);
        var cmd = Assert.IsType<LspCommand>(actions[0].Command);
        Assert.Equal("editor.action.organizeImports", cmd.Command);
        var args = Assert.IsType<JsonArray>(cmd.Arguments);
        Assert.Single(args);
        Assert.NotNull(actions[0].Raw);
    }

    [Fact]
    public void ParseCodeActions_top_level_Command_shape()
    {
        var json = JsonNode.Parse("""
            [{"title":"Organize Imports","command":"source.organizeImports","arguments":[1,"file:///a.ts"]}]
            """);
        var actions = LspCodeActionParser.ParseCodeActions(json);
        Assert.Single(actions);
        Assert.True(actions[0].HasCommandOnly);
        var cmd = Assert.IsType<LspCommand>(actions[0].Command);
        Assert.Equal("source.organizeImports", cmd.Command);
        var args = Assert.IsType<JsonArray>(cmd.Arguments);
        Assert.Equal(2, args.Count);
    }

    [Fact]
    public void ParseCodeActions_keeps_edit_and_command()
    {
        var json = JsonNode.Parse("""
            [{
              "title":"Extract method",
              "kind":"refactor.extract",
              "edit":{"changes":{"file:///a.ts":[{"range":{"start":{"line":0,"character":0},"end":{"line":0,"character":1}},"newText":"x"}]}},
              "command":{"title":"Rename","command":"editor.action.rename","arguments":[]}
            }]
            """);
        var actions = LspCodeActionParser.ParseCodeActions(json);
        Assert.Single(actions);
        Assert.False(actions[0].HasCommandOnly);
        Assert.NotNull(actions[0].Edit);
        var cmd = Assert.IsType<LspCommand>(actions[0].Command);
        Assert.Equal("editor.action.rename", cmd.Command);
    }

    [Fact]
    public void ParseWorkspaceEdit_from_executeCommand_result()
    {
        var json = JsonNode.Parse("""
            {
              "changes":{
                "file:///C:/src/a.ts":[{"range":{"start":{"line":0,"character":0},"end":{"line":0,"character":0}},"newText":"import x;\n"}]
              }
            }
            """);

        var edit = LspCodeActionParser.ParseWorkspaceEdit(json);
        Assert.NotNull(edit);
        Assert.Single(edit!.DocumentEdits);
        Assert.Equal("import x;\n", edit.DocumentEdits[0].Edits[0].NewText);
    }

    [Fact]
    public void ParseWorkspaceEdit_from_applyEdit_params()
    {
        var json = JsonNode.Parse("""
            {
              "edit":{
                "documentChanges":[
                  {"kind":"create","uri":"file:///C:/src/new.ts"},
                  {"textDocument":{"uri":"file:///C:/src/new.ts","version":null},"edits":[{"range":{"start":{"line":0,"character":0},"end":{"line":0,"character":0}},"newText":"export {}\n"}]}
                ]
              }
            }
            """);

        Assert.NotNull(json);
        var edit = LspCodeActionParser.ParseWorkspaceEdit(json!["edit"]);
        Assert.NotNull(edit);
        Assert.Single(edit!.DocumentEdits);
        Assert.Single(edit.ResourceOperations);
        Assert.Equal(LspResourceOperationKind.Create, edit.ResourceOperations[0].Kind);
    }

    [Fact]
    public void ParseCodeActions_keeps_data_when_edit_omitted()
    {
        var json = JsonNode.Parse("""
            [{"title":"Add missing import","kind":"quickfix","data":{"id":42,"uri":"file:///a.ts"}}]
            """);
        var actions = LspCodeActionParser.ParseCodeActions(json);
        Assert.Single(actions);
        Assert.Equal("Add missing import", actions[0].Title);
        Assert.Null(actions[0].Edit);
        Assert.False(actions[0].HasCommandOnly);
        Assert.NotNull(actions[0].Raw);
        Assert.Equal(42, actions[0].Raw!["data"]!["id"]!.GetValue<int>());
    }

    [Fact]
    public void ParseCodeAction_resolved_payload_has_edit()
    {
        var json = JsonNode.Parse("""
            {
              "title":"Add missing import",
              "kind":"quickfix",
              "data":{"id":42},
              "edit":{"changes":{"file:///a.ts":[{"range":{"start":{"line":0,"character":0},"end":{"line":0,"character":0}},"newText":"import x;\n"}]}}
            }
            """);

        var action = LspCodeActionParser.ParseCodeAction(json);
        Assert.NotNull(action);
        Assert.Equal("Add missing import", action!.Title);
        Assert.NotNull(action.Edit);
        Assert.Single(action.Edit!.DocumentEdits);
        Assert.Equal("file:///a.ts", action.Edit.DocumentEdits[0].Uri);
        Assert.Equal("import x;\n", action.Edit.DocumentEdits[0].Edits[0].NewText);
        Assert.NotNull(action.Raw);
        Assert.Equal(42, action.Raw!["data"]!["id"]!.GetValue<int>());
    }
}
