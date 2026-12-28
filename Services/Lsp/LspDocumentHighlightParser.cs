using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace x_pad.Services.Lsp;

/// <summary>Pure parser for <c>textDocument/documentHighlight</c> payloads.</summary>
public static class LspDocumentHighlightParser
{
    public static IReadOnlyList<LspDocumentHighlight> Parse(JsonNode? node)
    {
        if (node is not JsonArray array)
            return [];

        var list = new List<LspDocumentHighlight>();
        foreach (var item in array)
        {
            var parsed = ParseOne(item);
            if (parsed != null)
                list.Add(parsed);
        }

        return list;
    }

    private static LspDocumentHighlight? ParseOne(JsonNode? node)
    {
        var range = LspSelectionRangeParser.ParseRange(node?["range"]);
        if (range == null)
            return null;

        var kind = LspFoldingRangeParser.ReadInt(node?["kind"]) ?? 1;
        if (kind is < 1 or > 3)
            kind = 1;

        return new LspDocumentHighlight
        {
            Line = range.Value.StartLine,
            Character = range.Value.StartCharacter,
            EndLine = range.Value.EndLine,
            EndCharacter = range.Value.EndCharacter,
            Kind = kind
        };
    }
}
