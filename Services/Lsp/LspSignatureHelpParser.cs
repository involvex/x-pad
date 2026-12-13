using System.Collections.Generic;
using System.Text;
using System.Text.Json.Nodes;

namespace x_pad.Services.Lsp;

/// <summary>Pure parsers for <c>textDocument/signatureHelp</c> payloads.</summary>
public static class LspSignatureHelpParser
{
    public static LspSignatureHelp? Parse(JsonNode? node)
    {
        if (node is not JsonObject)
            return null;

        if (node["signatures"] is not JsonArray signaturesArr || signaturesArr.Count == 0)
            return null;

        var signatures = new List<LspSignatureInformation>();
        foreach (var item in signaturesArr)
        {
            var sig = ParseSignature(item);
            if (sig != null)
                signatures.Add(sig);
        }

        if (signatures.Count == 0)
            return null;

        var activeSignature = node["activeSignature"]?.GetValue<int>() ?? 0;
        if (activeSignature < 0 || activeSignature >= signatures.Count)
            activeSignature = 0;

        var activeParameter = node["activeParameter"]?.GetValue<int>()
            ?? signatures[activeSignature].ActiveParameter
            ?? 0;

        return new LspSignatureHelp
        {
            Signatures = signatures,
            ActiveSignature = activeSignature,
            ActiveParameter = activeParameter
        };
    }

    /// <summary>Single-line label with the active parameter bracketed when possible.</summary>
    public static string FormatDisplay(LspSignatureHelp help)
    {
        if (help.Signatures.Count == 0)
            return "";

        var index = help.ActiveSignature;
        if (index < 0 || index >= help.Signatures.Count)
            index = 0;

        var sig = help.Signatures[index];
        var paramIndex = help.ActiveParameter;
        if (sig.ActiveParameter is int overrideParam)
            paramIndex = overrideParam;

        if (sig.Parameters.Count == 0 || paramIndex < 0 || paramIndex >= sig.Parameters.Count)
            return sig.Label;

        var paramLabel = sig.Parameters[paramIndex].Label;
        if (string.IsNullOrEmpty(paramLabel))
            return sig.Label;

        // Prefer numeric offset labels from LSP (tuple [start, end] stored as "start:end").
        if (TryParseOffsetLabel(paramLabel, out var start, out var end) &&
            start >= 0 && end <= sig.Label.Length && end > start)
        {
            return sig.Label[..start] + "[" + sig.Label[start..end] + "]" + sig.Label[end..];
        }

        var at = sig.Label.IndexOf(paramLabel, System.StringComparison.Ordinal);
        if (at < 0)
            return sig.Label + "  ·  " + paramLabel;

        return sig.Label[..at] + "[" + paramLabel + "]" + sig.Label[(at + paramLabel.Length)..];
    }

    public static string FormatDocumentation(LspSignatureHelp help)
    {
        if (help.Signatures.Count == 0)
            return "";

        var index = help.ActiveSignature;
        if (index < 0 || index >= help.Signatures.Count)
            index = 0;

        var sig = help.Signatures[index];
        var sb = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(sig.Documentation))
            sb.Append(sig.Documentation.Trim());

        var paramIndex = help.ActiveParameter;
        if (sig.ActiveParameter is int overrideParam)
            paramIndex = overrideParam;

        if (paramIndex >= 0 && paramIndex < sig.Parameters.Count)
        {
            var param = sig.Parameters[paramIndex];
            if (!string.IsNullOrWhiteSpace(param.Documentation))
            {
                if (sb.Length > 0)
                    sb.AppendLine().AppendLine();
                sb.Append(param.Label).Append(": ").Append(param.Documentation.Trim());
            }
        }

        return sb.ToString();
    }

    private static LspSignatureInformation? ParseSignature(JsonNode? item)
    {
        if (item == null)
            return null;

        var label = item["label"]?.GetValue<string>();
        if (string.IsNullOrEmpty(label))
            return null;

        var parameters = new List<LspParameterInformation>();
        if (item["parameters"] is JsonArray parms)
        {
            foreach (var p in parms)
            {
                var parsed = ParseParameter(p);
                if (parsed != null)
                    parameters.Add(parsed);
            }
        }

        return new LspSignatureInformation
        {
            Label = label,
            Documentation = ParseMarkup(item["documentation"]),
            Parameters = parameters,
            ActiveParameter = item["activeParameter"]?.GetValue<int>()
        };
    }

    private static LspParameterInformation? ParseParameter(JsonNode? item)
    {
        if (item == null)
            return null;

        var labelNode = item["label"];
        string label;
        if (labelNode is JsonArray offsets && offsets.Count >= 2)
        {
            var start = offsets[0]?.GetValue<int>() ?? 0;
            var end = offsets[1]?.GetValue<int>() ?? 0;
            label = $"{start}:{end}";
        }
        else
        {
            label = labelNode?.GetValue<string>() ?? "";
        }

        return new LspParameterInformation
        {
            Label = label,
            Documentation = ParseMarkup(item["documentation"])
        };
    }

    private static string? ParseMarkup(JsonNode? node)
    {
        if (node == null)
            return null;
        if (node is JsonValue value)
            return value.GetValue<string>();
        if (node["value"] != null)
            return node["value"]!.GetValue<string>();
        return node.ToJsonString();
    }

    private static bool TryParseOffsetLabel(string label, out int start, out int end)
    {
        start = 0;
        end = 0;
        var colon = label.IndexOf(':');
        if (colon <= 0)
            return false;
        return int.TryParse(label.AsSpan(0, colon), out start) &&
               int.TryParse(label.AsSpan(colon + 1), out end);
    }
}
