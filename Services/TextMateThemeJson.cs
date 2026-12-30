using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace x_pad.Services;

/// <summary>
/// VS Code JSON theme helpers: resolve <c>include</c> files and fold
/// <c>semanticTokenColors</c> into TextMate <c>tokenColors</c>.
/// Failures throw so callers can fall back to the original theme text.
/// </summary>
internal static class TextMateThemeJson
{
    public const int MaxIncludeDepth = 8;

    private static readonly JsonDocumentOptions ParseOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private static readonly Dictionary<string, string[]> SemanticScopeMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["namespace"] = ["entity.name.namespace", "entity.name.type.namespace"],
        ["type"] = ["entity.name.type", "support.type"],
        ["class"] = ["entity.name.type.class", "entity.name.class", "support.class"],
        ["enum"] = ["entity.name.type.enum"],
        ["interface"] = ["entity.name.type.interface"],
        ["struct"] = ["entity.name.type.struct"],
        ["typeParameter"] = ["entity.name.type.parameter"],
        ["parameter"] = ["variable.parameter"],
        ["variable"] = ["variable"],
        ["property"] = ["variable.other.property", "variable.other.object.property"],
        ["enumMember"] = ["variable.other.enummember", "constant.other.enum"],
        ["event"] = ["variable.other.event"],
        ["function"] = ["entity.name.function", "support.function"],
        ["method"] = ["entity.name.function.member", "entity.name.function"],
        ["macro"] = ["entity.name.function.macro"],
        ["keyword"] = ["keyword"],
        ["modifier"] = ["storage.modifier"],
        ["comment"] = ["comment"],
        ["string"] = ["string"],
        ["number"] = ["constant.numeric"],
        ["regexp"] = ["string.regexp"],
        ["operator"] = ["keyword.operator"],
        ["decorator"] = ["meta.decorator", "entity.name.function.decorator"]
    };

    /// <summary>Convert semantic colors on a single JSON theme with no include resolution.</summary>
    public static string PrepareJson(string text)
    {
        var node = ParseObject(text);
        ApplySemanticTokenColors(node);
        return node.ToJsonString();
    }

    /// <summary>Resolve includes relative to <paramref name="path"/> and apply semantic colors.</summary>
    public static string FlattenFile(string path)
    {
        var full = Path.GetFullPath(path);
        var rootDir = Path.GetDirectoryName(full)
            ?? throw new InvalidDataException("Theme path has no directory.");
        var merged = Resolve(full, rootDir, new HashSet<string>(StringComparer.OrdinalIgnoreCase), depth: 0);
        ApplySemanticTokenColors(merged);
        merged.Remove("include");
        merged.Remove("semanticTokenColors");
        return merged.ToJsonString();
    }

    public static bool LooksLikeJsonObject(string text)
    {
        var trimmed = text.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
        return trimmed.StartsWith('{');
    }

    private static JsonObject Resolve(string path, string rootDir, HashSet<string> seen, int depth)
    {
        if (depth > MaxIncludeDepth)
            throw new InvalidDataException("Theme include chain is too deep.");

        var full = Path.GetFullPath(path);
        if (!seen.Add(full))
            throw new InvalidDataException("Theme include cycle detected.");
        if (!File.Exists(full))
            throw new InvalidDataException("Included theme file was not found.");

        var info = new FileInfo(full);
        if (info.Length <= 0)
            throw new InvalidDataException("Included theme file is empty.");
        if (info.Length > TextMateThemeLoader.MaxThemeBytes)
            throw new InvalidDataException("Included theme file is larger than 2 MB.");

        var text = File.ReadAllText(full);
        var node = ParseThemeText(text);
        var include = ReadInclude(node);
        if (include == null)
            return node;

        var includePath = ResolveIncludePath(full, include, rootDir);
        var parent = Resolve(includePath, rootDir, seen, depth + 1);
        return Merge(parent, node);
    }

    private static JsonObject ParseThemeText(string text)
    {
        var trimmed = text.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
        if (trimmed.StartsWith('<'))
        {
            var json = TextMateThemeLoader.ConvertThemeTextToJson(trimmed);
            return ParseObject(json);
        }

        return ParseObject(trimmed);
    }

    private static JsonObject ParseObject(string text)
    {
        JsonNode? node;
        try
        {
            node = JsonNode.Parse(text, documentOptions: ParseOptions);
        }
        catch (Exception ex)
        {
            throw new InvalidDataException("Theme JSON could not be parsed.", ex);
        }

        return node as JsonObject
            ?? throw new InvalidDataException("Theme JSON must be an object.");
    }

    private static string? ReadInclude(JsonObject node)
    {
        if (!node.TryGetPropertyValue("include", out var value) || value == null)
            return null;
        if (value is JsonValue jsonValue && jsonValue.TryGetValue<string>(out var include) &&
            !string.IsNullOrWhiteSpace(include))
            return include.Trim();
        throw new InvalidDataException("Theme include must be a relative file path.");
    }

    private static string ResolveIncludePath(string currentFile, string include, string rootDir)
    {
        if (Path.IsPathRooted(include))
            throw new InvalidDataException("Theme include must be a relative path.");

        var currentDir = Path.GetDirectoryName(currentFile)
            ?? throw new InvalidDataException("Theme path has no directory.");
        var combined = Path.GetFullPath(Path.Combine(currentDir, include));
        if (!File.Exists(combined))
        {
            var withJson = combined + ".json";
            var withTm = combined + ".tmTheme";
            if (File.Exists(withJson))
                combined = withJson;
            else if (File.Exists(withTm))
                combined = withTm;
        }

        if (!IsUnderRoot(combined, rootDir))
            throw new InvalidDataException("Theme include escapes the theme directory.");
        if (!File.Exists(combined))
            throw new InvalidDataException("Included theme file was not found.");
        return combined;
    }

    internal static bool IsUnderRoot(string candidate, string rootDir)
    {
        var root = Path.GetFullPath(rootDir)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(candidate);
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        return full.StartsWith(root, comparison) ||
               string.Equals(
                   full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                   root.TrimEnd(Path.DirectorySeparatorChar),
                   comparison);
    }

    private static JsonObject Merge(JsonObject parent, JsonObject child)
    {
        var merged = parent.DeepClone()!.AsObject();
        foreach (var pair in child)
        {
            if (pair.Key is "tokenColors" or "settings")
            {
                merged[pair.Key] = ConcatArrays(merged[pair.Key], pair.Value);
                continue;
            }

            if (pair.Key is "colors" or "semanticTokenColors")
            {
                merged[pair.Key] = OverlayObjects(merged[pair.Key], pair.Value);
                continue;
            }

            if (pair.Key == "include")
                continue;

            merged[pair.Key] = pair.Value?.DeepClone();
        }

        return merged;
    }

    private static JsonNode ConcatArrays(JsonNode? parent, JsonNode? child)
    {
        var result = new JsonArray();
        AppendArray(result, parent);
        AppendArray(result, child);
        return result;
    }

    private static void AppendArray(JsonArray target, JsonNode? source)
    {
        if (source is not JsonArray array)
            return;
        foreach (var item in array)
            target.Add(item?.DeepClone());
    }

    private static JsonNode OverlayObjects(JsonNode? parent, JsonNode? child)
    {
        var result = parent is JsonObject parentObj
            ? parentObj.DeepClone()!.AsObject()
            : new JsonObject();
        if (child is not JsonObject childObj)
            return result;

        foreach (var pair in childObj)
            result[pair.Key] = pair.Value?.DeepClone();
        return result;
    }

    private static void ApplySemanticTokenColors(JsonObject node)
    {
        if (!node.TryGetPropertyValue("semanticTokenColors", out var semanticNode) ||
            semanticNode is not JsonObject semantic ||
            semantic.Count == 0)
            return;

        var tokens = node["tokenColors"] as JsonArray ?? [];
        if (node["tokenColors"] is not JsonArray)
            node["tokenColors"] = tokens;

        foreach (var pair in semantic)
        {
            if (!TryReadSemanticStyle(pair.Value, out var foreground, out var fontStyle))
                continue;

            var settings = new JsonObject();
            if (!string.IsNullOrWhiteSpace(foreground))
                settings["foreground"] = foreground;
            if (!string.IsNullOrWhiteSpace(fontStyle))
                settings["fontStyle"] = fontStyle;
            if (settings.Count == 0)
                continue;

            tokens.Add(new JsonObject
            {
                ["scope"] = ToScopeArray(pair.Key),
                ["settings"] = settings
            });
        }
    }

    private static JsonArray ToScopeArray(string key)
    {
        var scopes = new JsonArray { key };
        var type = key.Split('.', 2)[0];
        if (SemanticScopeMap.TryGetValue(type, out var mapped))
        {
            foreach (var scope in mapped)
            {
                if (!string.Equals(scope, key, StringComparison.OrdinalIgnoreCase))
                    scopes.Add(scope);
            }
        }

        return scopes;
    }

    private static bool TryReadSemanticStyle(JsonNode? value, out string? foreground, out string? fontStyle)
    {
        foreground = null;
        fontStyle = null;
        if (value is JsonValue jsonValue && jsonValue.TryGetValue<string>(out var color) &&
            !string.IsNullOrWhiteSpace(color))
        {
            foreground = color.Trim();
            return true;
        }

        if (value is not JsonObject obj)
            return false;

        if (obj["foreground"] is JsonValue fg && fg.TryGetValue<string>(out var fgText) &&
            !string.IsNullOrWhiteSpace(fgText))
            foreground = fgText.Trim();

        if (obj["fontStyle"] is JsonValue fs && fs.TryGetValue<string>(out var fsText) &&
            !string.IsNullOrWhiteSpace(fsText))
            fontStyle = fsText.Trim();

        var bold = obj["bold"] is JsonValue b && b.TryGetValue<bool>(out var isBold) && isBold;
        var italic = obj["italic"] is JsonValue i && i.TryGetValue<bool>(out var isItalic) && isItalic;
        var underline = obj["underline"] is JsonValue u && u.TryGetValue<bool>(out var isUnderline) && isUnderline;
        if (bold || italic || underline)
        {
            var parts = new List<string>();
            if (bold) parts.Add("bold");
            if (italic) parts.Add("italic");
            if (underline) parts.Add("underline");
            fontStyle = string.Join(" ", parts);
        }

        return foreground != null || fontStyle != null;
    }
}
