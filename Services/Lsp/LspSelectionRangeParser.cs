using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace x_pad.Services.Lsp;

/// <summary>Pure parser for <c>textDocument/selectionRange</c> payloads.</summary>
public static class LspSelectionRangeParser
{
    /// <summary>
    /// Flatten the first SelectionRange chain innermost-first.
    /// A result array is one chain per requested position; x-pad asks for the caret only.
    /// </summary>
    public static IReadOnlyList<LspTextRange> Parse(JsonNode? node)
    {
        JsonNode? chain = node;
        if (node is JsonArray array)
            chain = array.Count > 0 ? array[0] : null;

        var list = new List<LspTextRange>();
        var seen = new HashSet<LspTextRange>();
        while (chain != null)
        {
            var range = ParseRange(chain["range"]);
            if (range != null && seen.Add(range.Value))
                list.Add(range.Value);

            chain = chain["parent"];
        }

        return list;
    }

    internal static LspTextRange? ParseRange(JsonNode? range)
    {
        if (range == null)
            return null;

        var start = range["start"];
        var end = range["end"];
        var startLine = LspFoldingRangeParser.ReadInt(start?["line"]);
        var startCharacter = LspFoldingRangeParser.ReadInt(start?["character"]);
        var endLine = LspFoldingRangeParser.ReadInt(end?["line"]);
        var endCharacter = LspFoldingRangeParser.ReadInt(end?["character"]);
        if (startLine is null || startCharacter is null || endLine is null || endCharacter is null)
            return null;
        if (startLine < 0 || endLine < 0 || startCharacter < 0 || endCharacter < 0)
            return null;
        if (endLine < startLine || (endLine == startLine && endCharacter < startCharacter))
            return null;

        return new LspTextRange(startLine.Value, startCharacter.Value, endLine.Value, endCharacter.Value);
    }
}
