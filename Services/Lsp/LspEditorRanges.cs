namespace x_pad.Services.Lsp;

/// <summary>One <c>textDocument/foldingRange</c> entry. Lines and characters are 0-based.</summary>
public sealed class LspFoldingRange
{
    public required int StartLine { get; init; }
    public required int EndLine { get; init; }
    public int? StartCharacter { get; init; }
    public int? EndCharacter { get; init; }
    public string? Kind { get; init; }
}

/// <summary>One <c>textDocument/documentHighlight</c> range. Lines and characters are 0-based.</summary>
public sealed class LspDocumentHighlight
{
    public required int Line { get; init; }
    public required int Character { get; init; }
    public required int EndLine { get; init; }
    public required int EndCharacter { get; init; }
    /// <summary>1 text, 2 read, 3 write. Missing kind is treated as text.</summary>
    public int Kind { get; init; } = 1;
}

/// <summary>A 0-based LSP range used by selectionRange and highlight mapping.</summary>
public readonly record struct LspTextRange(
    int StartLine,
    int StartCharacter,
    int EndLine,
    int EndCharacter);
