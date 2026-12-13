using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using x_pad.Services.Lsp;

namespace x_pad.Services;

/// <summary>
/// Per-URI LSP diagnostic store with severity filtering. Pure logic for unit tests.
/// </summary>
public sealed class ProblemsDiagnosticsStore
{
    private readonly Dictionary<string, IReadOnlyList<LspDiagnostic>> _byUri =
        new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, IReadOnlyList<LspDiagnostic>> Snapshot => _byUri;

    public void SetDiagnostics(string uri, IReadOnlyList<LspDiagnostic> diagnostics)
    {
        if (string.IsNullOrWhiteSpace(uri))
            return;

        if (diagnostics.Count == 0)
        {
            _byUri.Remove(uri);
            return;
        }

        _byUri[uri] = diagnostics;
    }

    public void Clear() => _byUri.Clear();

    /// <summary>
    /// Flatten to problem rows. <paramref name="maxSeverity"/> is the worst severity to include
    /// (1=Error … 4=Hint); null means all.
    /// </summary>
    public IReadOnlyList<ProblemEntry> BuildEntries(int? maxSeverity = null)
    {
        var list = new List<ProblemEntry>();
        foreach (var (uri, diagnostics) in _byUri)
        {
            var path = LspNavigationParser.TryUriToLocalPath(uri) ?? uri;
            var fileName = Path.GetFileName(path);
            foreach (var d in diagnostics)
            {
                var severity = d.Severity is >= 1 and <= 4 ? d.Severity : 1;
                if (maxSeverity is int max && severity > max)
                    continue;

                list.Add(new ProblemEntry(
                    Uri: uri,
                    FilePath: path,
                    FileName: fileName,
                    Severity: severity,
                    Line: d.Range.Start.Line,
                    Character: d.Range.Start.Character,
                    EndLine: d.Range.End.Line,
                    EndCharacter: d.Range.End.Character,
                    Message: d.Message ?? "",
                    Source: d.Source));
            }
        }

        return list
            .OrderBy(e => e.Severity)
            .ThenBy(e => e.FileName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(e => e.Line)
            .ThenBy(e => e.Character)
            .ToList();
    }
}

public sealed record ProblemEntry(
    string Uri,
    string FilePath,
    string FileName,
    int Severity,
    int Line,
    int Character,
    int EndLine,
    int EndCharacter,
    string Message,
    string? Source)
{
    public string SeverityLabel => Severity switch
    {
        1 => "Error",
        2 => "Warning",
        3 => "Info",
        _ => "Hint"
    };

    public string DisplayLine =>
        $"{SeverityLabel}  {FileName}:{Line + 1}  {Message}";
}
