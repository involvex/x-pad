using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace x_pad.Services.Lsp;

/// <summary>Pure parsers for codeAction / WorkspaceEdit payloads.</summary>
public static class LspCodeActionParser
{
    public static IReadOnlyList<LspCodeAction> ParseCodeActions(JsonNode? node)
    {
        if (node is not JsonArray array)
            return [];

        var list = new List<LspCodeAction>();
        foreach (var item in array)
        {
            var action = ParseOne(item);
            if (action != null)
                list.Add(action);
        }

        return list
            .OrderByDescending(a => a.IsPreferred)
            .ThenBy(a => a.Title, System.StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Parse a single CodeAction (e.g. <c>codeAction/resolve</c> result).</summary>
    public static LspCodeAction? ParseCodeAction(JsonNode? node) => ParseOne(node);

    public static LspWorkspaceEdit? ParseWorkspaceEdit(JsonNode? node)
    {
        if (node == null)
            return null;

        var byUri = new Dictionary<string, List<LspTextEdit>>(System.StringComparer.OrdinalIgnoreCase);
        var resourceOps = new List<LspResourceOperation>();

        if (node["documentChanges"] is JsonArray docChanges)
        {
            foreach (var change in docChanges)
            {
                if (change == null)
                    continue;

                var kind = change["kind"]?.GetValue<string>();
                if (!string.IsNullOrWhiteSpace(kind))
                {
                    var op = ParseResourceOperation(kind!, change);
                    if (op != null)
                        resourceOps.Add(op);
                    continue;
                }

                var uri = change["textDocument"]?["uri"]?.GetValue<string>();
                if (string.IsNullOrWhiteSpace(uri))
                    continue;
                if (change["edits"] is not JsonArray edits)
                    continue;
                AddEdits(byUri, uri!, edits);
            }
        }

        if (node["changes"] is JsonObject changes)
        {
            foreach (var (uri, value) in changes)
            {
                if (value is not JsonArray edits)
                    continue;
                AddEdits(byUri, uri, edits);
            }
        }

        if (byUri.Count == 0 && resourceOps.Count == 0)
            return null;

        return new LspWorkspaceEdit
        {
            DocumentEdits = byUri
                .Select(kv => new LspDocumentEdit { Uri = kv.Key, Edits = kv.Value })
                .ToList(),
            ResourceOperations = resourceOps
        };
    }

    private static LspResourceOperation? ParseResourceOperation(string kind, JsonNode change)
    {
        var options = change["options"];
        return kind switch
        {
            "create" => ParseCreate(change, options),
            "rename" => ParseRename(change, options),
            "delete" => ParseDelete(change, options),
            _ => null
        };
    }

    private static LspResourceOperation? ParseCreate(JsonNode change, JsonNode? options)
    {
        var uri = change["uri"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(uri))
            return null;

        return new LspResourceOperation
        {
            Kind = LspResourceOperationKind.Create,
            Uri = uri,
            Overwrite = options?["overwrite"]?.GetValue<bool>() == true,
            IgnoreIfExists = options?["ignoreIfExists"]?.GetValue<bool>() == true
        };
    }

    private static LspResourceOperation? ParseRename(JsonNode change, JsonNode? options)
    {
        var oldUri = change["oldUri"]?.GetValue<string>();
        var newUri = change["newUri"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(oldUri) || string.IsNullOrWhiteSpace(newUri))
            return null;

        return new LspResourceOperation
        {
            Kind = LspResourceOperationKind.Rename,
            OldUri = oldUri,
            NewUri = newUri,
            Overwrite = options?["overwrite"]?.GetValue<bool>() == true,
            IgnoreIfExists = options?["ignoreIfExists"]?.GetValue<bool>() == true
        };
    }

    private static LspResourceOperation? ParseDelete(JsonNode change, JsonNode? options)
    {
        var uri = change["uri"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(uri))
            return null;

        return new LspResourceOperation
        {
            Kind = LspResourceOperationKind.Delete,
            Uri = uri,
            Recursive = options?["recursive"]?.GetValue<bool>() == true,
            IgnoreIfNotExists = options?["ignoreIfNotExists"]?.GetValue<bool>() == true
        };
    }

    private static LspCodeAction? ParseOne(JsonNode? node)
    {
        if (node == null)
            return null;

        var title = node["title"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(title))
            return null;

        var raw = node.DeepClone();
        var edit = ParseWorkspaceEdit(node["edit"]);
        var command = ParseCommand(node);

        return new LspCodeAction
        {
            Title = title!,
            Kind = node["kind"]?.GetValue<string>(),
            IsPreferred = node["isPreferred"]?.GetValue<bool>() == true,
            Edit = edit,
            Command = command,
            HasCommandOnly = edit == null && command != null,
            Raw = raw
        };
    }

    /// <summary>
    /// Parse an LSP <c>Command</c> from a CodeAction (<c>command</c> object) or a top-level
    /// Command item (<c>command</c> string + optional <c>arguments</c>).
    /// </summary>
    public static LspCommand? ParseCommand(JsonNode? node)
    {
        if (node == null)
            return null;

        var commandNode = node["command"];
        if (commandNode is JsonValue commandValue)
        {
            var name = commandValue.GetValue<string>();
            if (string.IsNullOrWhiteSpace(name))
                return null;

            return new LspCommand
            {
                Command = name,
                Arguments = CloneArguments(node["arguments"] as JsonArray)
            };
        }

        if (commandNode is JsonObject commandObj)
        {
            var name = commandObj["command"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(name))
                return null;

            return new LspCommand
            {
                Command = name,
                Arguments = CloneArguments(commandObj["arguments"] as JsonArray)
            };
        }

        return null;
    }

    private static JsonArray? CloneArguments(JsonArray? arguments)
    {
        if (arguments == null)
            return null;

        if (arguments.DeepClone() is JsonArray clone)
            return clone;

        return null;
    }

    /// <summary>
    /// Parse a <c>TextEdit[]</c> (e.g. <c>textDocument/formatting</c>).
    /// Returns an empty list for null / empty array; null when the node is not an array.
    /// </summary>
    public static IReadOnlyList<LspTextEdit>? ParseTextEdits(JsonNode? node)
    {
        if (node is null)
            return [];

        if (node is not JsonArray array)
            return null;

        var list = new List<LspTextEdit>();
        foreach (var item in array)
        {
            var parsed = ParseTextEdit(item);
            if (parsed != null)
                list.Add(parsed);
        }

        return list;
    }

    private static void AddEdits(
        Dictionary<string, List<LspTextEdit>> byUri,
        string uri,
        JsonArray edits)
    {
        if (!byUri.TryGetValue(uri, out var list))
        {
            list = [];
            byUri[uri] = list;
        }

        foreach (var edit in edits)
        {
            var parsed = ParseTextEdit(edit);
            if (parsed != null)
                list.Add(parsed);
        }
    }

    private static LspTextEdit? ParseTextEdit(JsonNode? node)
    {
        if (node == null)
            return null;

        var range = node["range"];
        var start = range?["start"];
        var end = range?["end"];
        var newText = node["newText"]?.GetValue<string>();
        if (start == null || end == null || newText == null)
            return null;

        return new LspTextEdit
        {
            StartLine = start["line"]?.GetValue<int>() ?? 0,
            StartCharacter = start["character"]?.GetValue<int>() ?? 0,
            EndLine = end["line"]?.GetValue<int>() ?? 0,
            EndCharacter = end["character"]?.GetValue<int>() ?? 0,
            NewText = newText
        };
    }
}
