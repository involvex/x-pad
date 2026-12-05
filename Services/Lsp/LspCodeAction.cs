using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace x_pad.Services.Lsp;

public sealed class LspTextEdit
{
    public required int StartLine { get; init; }
    public required int StartCharacter { get; init; }
    public required int EndLine { get; init; }
    public required int EndCharacter { get; init; }
    public required string NewText { get; init; }
}

public sealed class LspDocumentEdit
{
    public required string Uri { get; init; }
    public required IReadOnlyList<LspTextEdit> Edits { get; init; }
}

public enum LspResourceOperationKind
{
    Create,
    Rename,
    Delete
}

/// <summary>
/// LSP <c>CreateFile</c> / <c>RenameFile</c> / <c>DeleteFile</c> from <c>documentChanges</c>.
/// </summary>
public sealed class LspResourceOperation
{
    public required LspResourceOperationKind Kind { get; init; }
    public string? Uri { get; init; }
    public string? OldUri { get; init; }
    public string? NewUri { get; init; }
    public bool Overwrite { get; init; }
    public bool IgnoreIfExists { get; init; }
    public bool Recursive { get; init; }
    public bool IgnoreIfNotExists { get; init; }
}

public sealed class LspWorkspaceEdit
{
    public required IReadOnlyList<LspDocumentEdit> DocumentEdits { get; init; }
    public IReadOnlyList<LspResourceOperation> ResourceOperations { get; init; } = [];
}

/// <summary>
/// LSP <c>Command</c> for <c>workspace/executeCommand</c> (RPC to the language server, not a shell).
/// </summary>
public sealed class LspCommand
{
    public required string Command { get; init; }
    public JsonArray? Arguments { get; init; }
}

public sealed class LspCodeAction
{
    public required string Title { get; init; }
    public string? Kind { get; init; }
    public bool IsPreferred { get; init; }
    public LspWorkspaceEdit? Edit { get; init; }
    public LspCommand? Command { get; init; }
    public bool HasCommandOnly { get; init; }

    /// <summary>
    /// Original action JSON (including <c>data</c>) for <c>codeAction/resolve</c>.
    /// </summary>
    public JsonNode? Raw { get; init; }
}
