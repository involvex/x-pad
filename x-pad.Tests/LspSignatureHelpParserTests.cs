using System.Text.Json.Nodes;
using x_pad.Services.Lsp;

namespace x_pad.Tests;

public class LspSignatureHelpParserTests
{
    [Fact]
    public void Parse_null_or_empty_returns_null()
    {
        Assert.Null(LspSignatureHelpParser.Parse(null));
        Assert.Null(LspSignatureHelpParser.Parse(JsonNode.Parse("""{"signatures":[]}""")));
    }

    [Fact]
    public void Parse_basic_signature_with_string_parameter_labels()
    {
        var json = JsonNode.Parse("""
            {
              "signatures": [
                {
                  "label": "foo(a: number, b: string): void",
                  "documentation": "Does foo",
                  "parameters": [
                    {"label": "a: number", "documentation": "first"},
                    {"label": "b: string", "documentation": "second"}
                  ]
                }
              ],
              "activeSignature": 0,
              "activeParameter": 1
            }
            """);

        var help = LspSignatureHelpParser.Parse(json);
        Assert.NotNull(help);
        Assert.Single(help!.Signatures);
        Assert.Equal(0, help.ActiveSignature);
        Assert.Equal(1, help.ActiveParameter);
        Assert.Equal(2, help.Signatures[0].Parameters.Count);
        Assert.Equal("first", help.Signatures[0].Parameters[0].Documentation);

        var display = LspSignatureHelpParser.FormatDisplay(help);
        Assert.Contains("[b: string]", display, StringComparison.Ordinal);
        Assert.Contains("Does foo", LspSignatureHelpParser.FormatDocumentation(help), StringComparison.Ordinal);
        Assert.Contains("b: string: second", LspSignatureHelpParser.FormatDocumentation(help), StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_offset_parameter_labels()
    {
        var json = JsonNode.Parse("""
            {
              "signatures": [
                {
                  "label": "bar(x: int, y: int)",
                  "parameters": [
                    {"label": [4, 10]},
                    {"label": [12, 18]}
                  ]
                }
              ],
              "activeSignature": 0,
              "activeParameter": 0
            }
            """);

        var help = LspSignatureHelpParser.Parse(json);
        Assert.NotNull(help);
        Assert.Equal("4:10", help!.Signatures[0].Parameters[0].Label);

        var display = LspSignatureHelpParser.FormatDisplay(help);
        Assert.Contains("[x: int]", display, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatDisplay_clamps_active_signature_index()
    {
        var help = new LspSignatureHelp
        {
            Signatures =
            [
                new LspSignatureInformation { Label = "only()" }
            ],
            ActiveSignature = 5,
            ActiveParameter = 0
        };

        Assert.Equal("only()", LspSignatureHelpParser.FormatDisplay(help));
    }
}
