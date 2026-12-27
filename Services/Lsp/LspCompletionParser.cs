using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace x_pad.Services.Lsp;

/// <summary>Pure parsers for <c>textDocument/completion</c> and <c>completionItem/resolve</c>.</summary>
public static class LspCompletionParser
{
    public const int InsertTextFormatPlain = 1;
    public const int InsertTextFormatSnippet = 2;

    public static IReadOnlyList<LspCompletionItem> ParseCompletion(JsonNode? node)
    {
        if (node == null)
            return [];

        JsonArray? items = null;
        if (node is JsonArray arr)
            items = arr;
        else if (node["items"] is JsonArray nested)
            items = nested;

        if (items == null)
            return [];

        var list = new List<LspCompletionItem>();
        foreach (var item in items)
        {
            var parsed = ParseItem(item);
            if (parsed != null)
                list.Add(parsed);
        }

        return list
            .OrderBy(i => i.SortText ?? i.Label, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.Label, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Parse a single CompletionItem (e.g. <c>completionItem/resolve</c> result).</summary>
    public static LspCompletionItem? ParseItem(JsonNode? node)
    {
        if (node is not JsonObject obj)
            return null;

        var label = ReadLabel(obj);
        if (string.IsNullOrEmpty(label) && obj["insertText"] == null && obj["textEdit"] == null)
            return null;

        return new LspCompletionItem
        {
            Label = label ?? "",
            Detail = ReadString(obj["detail"]),
            Documentation = ParseMarkup(obj["documentation"]),
            InsertText = ReadString(obj["insertText"]),
            InsertTextFormat = ReadInt(obj["insertTextFormat"]),
            FilterText = ReadString(obj["filterText"]),
            SortText = ReadString(obj["sortText"]),
            Kind = ReadInt(obj["kind"]),
            TextEdit = ParseTextEdit(obj["textEdit"]),
            AdditionalTextEdits = ParseTextEdits(obj["additionalTextEdits"]),
            Raw = obj.DeepClone()
        };
    }

    /// <summary>
    /// Overlay resolve fields onto the original item. Missing resolve values keep the original.
    /// </summary>
    public static LspCompletionItem Merge(LspCompletionItem original, LspCompletionItem resolved)
    {
        return new LspCompletionItem
        {
            Label = string.IsNullOrEmpty(resolved.Label) ? original.Label : resolved.Label,
            Detail = resolved.Detail ?? original.Detail,
            Documentation = resolved.Documentation ?? original.Documentation,
            InsertText = resolved.InsertText ?? original.InsertText,
            InsertTextFormat = resolved.InsertTextFormat ?? original.InsertTextFormat,
            FilterText = resolved.FilterText ?? original.FilterText,
            SortText = resolved.SortText ?? original.SortText,
            Kind = resolved.Kind ?? original.Kind,
            TextEdit = resolved.TextEdit ?? original.TextEdit,
            AdditionalTextEdits = resolved.AdditionalTextEdits.Count > 0
                ? resolved.AdditionalTextEdits
                : original.AdditionalTextEdits,
            Raw = resolved.Raw ?? original.Raw
        };
    }

    public static string? ParseMarkup(JsonNode? node)
    {
        if (node == null)
            return null;
        if (node is JsonValue value)
            return value.ToString();
        if (node is JsonObject obj && obj["value"] != null)
            return obj["value"]!.GetValue<string>();
        if (node is JsonArray array)
        {
            var parts = new List<string>();
            foreach (var part in array)
            {
                var text = ParseMarkup(part);
                if (!string.IsNullOrWhiteSpace(text))
                    parts.Add(text);
            }
            return parts.Count == 0 ? null : string.Join("\n", parts);
        }

        return node.ToJsonString();
    }

    internal static LspTextEdit? ParseTextEdit(JsonNode? node)
    {
        if (node == null)
            return null;

        var newText = ReadString(node["newText"]);
        if (newText == null)
            return null;

        // InsertReplaceEdit: prefer the insert range while the user is typing a prefix.
        var range = node["insert"] ?? node["replace"] ?? node["range"];
        var start = range?["start"];
        var end = range?["end"];
        if (start == null || end == null)
            return null;

        return new LspTextEdit
        {
            StartLine = ReadInt(start["line"]) ?? 0,
            StartCharacter = ReadInt(start["character"]) ?? 0,
            EndLine = ReadInt(end["line"]) ?? 0,
            EndCharacter = ReadInt(end["character"]) ?? 0,
            NewText = newText
        };
    }

    private static IReadOnlyList<LspTextEdit> ParseTextEdits(JsonNode? node)
    {
        if (node is not JsonArray array)
            return [];

        var list = new List<LspTextEdit>();
        foreach (var item in array)
        {
            var parsed = ParseTextEdit(item);
            if (parsed != null)
                list.Add(parsed);
        }

        return list;
    }

    private static string? ReadLabel(JsonObject obj)
    {
        var label = obj["label"];
        if (label is JsonValue)
            return ReadString(label);
        if (label is JsonObject labelObj)
            return ReadString(labelObj["label"]);
        return null;
    }

    private static string? ReadString(JsonNode? node)
    {
        if (node is JsonValue value && value.TryGetValue(out string? text))
            return text;
        return node?.GetValue<string>();
    }

    private static int? ReadInt(JsonNode? node)
    {
        if (node is JsonValue value && value.TryGetValue(out int number))
            return number;
        return null;
    }
}
