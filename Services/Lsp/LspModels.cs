using System.Collections.Generic;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace x_pad.Services.Lsp;

public sealed class LspPosition
{
    [JsonPropertyName("line")]
    public int Line { get; set; }

    [JsonPropertyName("character")]
    public int Character { get; set; }
}

public sealed class LspRange
{
    [JsonPropertyName("start")]
    public LspPosition Start { get; set; } = new();

    [JsonPropertyName("end")]
    public LspPosition End { get; set; } = new();
}

public sealed class LspDiagnostic
{
    [JsonPropertyName("range")]
    public LspRange Range { get; set; } = new();

    [JsonPropertyName("severity")]
    public int Severity { get; set; } = 1;

    [JsonPropertyName("message")]
    public string Message { get; set; } = "";

    [JsonPropertyName("source")]
    public string? Source { get; set; }
}

public sealed class LspCompletionItem
{
    public string Label { get; set; } = "";
    public string? Detail { get; set; }
    public string? Documentation { get; set; }
    public string? InsertText { get; set; }
    public int? InsertTextFormat { get; set; }
    public string? FilterText { get; set; }
    public string? SortText { get; set; }
    public int? Kind { get; set; }
    public LspTextEdit? TextEdit { get; set; }
    public IReadOnlyList<LspTextEdit> AdditionalTextEdits { get; set; } = [];

    /// <summary>Original completion JSON (including <c>data</c>) for <c>completionItem/resolve</c>.</summary>
    public JsonNode? Raw { get; set; }

    public bool IsSnippet => InsertTextFormat == 2;

    public string InsertionText =>
        !string.IsNullOrEmpty(InsertText) ? InsertText! :
        !string.IsNullOrEmpty(TextEdit?.NewText) ? TextEdit!.NewText :
        Label;
}

public sealed class LspHover
{
    [JsonPropertyName("contents")]
    public object? Contents { get; set; }
}

public sealed class LspSignatureHelp
{
    public IReadOnlyList<LspSignatureInformation> Signatures { get; init; } = [];
    public int ActiveSignature { get; init; }
    public int ActiveParameter { get; init; }
}

public sealed class LspSignatureInformation
{
    public string Label { get; init; } = "";
    public string? Documentation { get; init; }
    public IReadOnlyList<LspParameterInformation> Parameters { get; init; } = [];
    public int? ActiveParameter { get; init; }
}

public sealed class LspParameterInformation
{
    public string Label { get; init; } = "";
    public string? Documentation { get; init; }
}

public sealed class LspPublishDiagnostics
{
    [JsonPropertyName("uri")]
    public string Uri { get; set; } = "";

    [JsonPropertyName("diagnostics")]
    public List<LspDiagnostic> Diagnostics { get; set; } = [];
}
