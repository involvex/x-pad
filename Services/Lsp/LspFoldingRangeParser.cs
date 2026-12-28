using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace x_pad.Services.Lsp;

/// <summary>Pure parser for <c>textDocument/foldingRange</c> payloads.</summary>
public static class LspFoldingRangeParser
{
    public static IReadOnlyList<LspFoldingRange> Parse(JsonNode? node)
    {
        if (node is not JsonArray array)
            return [];

        var list = new List<LspFoldingRange>();
        foreach (var item in array)
        {
            var parsed = ParseOne(item);
            if (parsed != null)
                list.Add(parsed);
        }

        return list;
    }

    private static LspFoldingRange? ParseOne(JsonNode? node)
    {
        if (node is not JsonObject)
            return null;

        var startLine = ReadInt(node["startLine"]);
        var endLine = ReadInt(node["endLine"]);
        if (startLine is null || endLine is null)
            return null;
        if (startLine < 0 || endLine < 0 || startLine > endLine)
            return null;

        var startCharacter = ReadInt(node["startCharacter"]);
        var endCharacter = ReadInt(node["endCharacter"]);
        if (startCharacter is < 0)
            startCharacter = 0;
        if (endCharacter is < 0)
            endCharacter = 0;

        if (startLine == endLine &&
            startCharacter is int sc &&
            endCharacter is int ec &&
            sc >= ec)
            return null;

        return new LspFoldingRange
        {
            StartLine = startLine.Value,
            EndLine = endLine.Value,
            StartCharacter = startCharacter,
            EndCharacter = endCharacter,
            Kind = node["kind"] is JsonValue kindValue && kindValue.TryGetValue(out string? kind)
                ? kind
                : null
        };
    }

    internal static int? ReadInt(JsonNode? node)
    {
        if (node is JsonValue value && value.TryGetValue(out int number))
            return number;
        return null;
    }
}
