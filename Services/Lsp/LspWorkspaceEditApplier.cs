using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AvaloniaEdit.Document;

namespace x_pad.Services.Lsp;

public sealed class LspApplyEditResult
{
    public int DocumentsTouched { get; init; }
    public int EditsApplied { get; init; }
    public int ResourceOperationsApplied { get; init; }
    public IReadOnlyList<string> Errors { get; init; } = [];
}

/// <summary>Applies LSP workspace edits to open documents or on-disk files.</summary>
public static class LspWorkspaceEditApplier
{
    /// <param name="resolveOpenDocument">Returns the live document for a local path, or null.</param>
    /// <param name="workspaceRoot">When set, every path in the edit must stay under this folder.</param>
    /// <param name="onFileRenamed">Retarget open tabs after a successful rename (oldPath, newPath).</param>
    /// <param name="onFileDeleted">Close or clear open tabs after a successful delete.</param>
    public static async Task<LspApplyEditResult> ApplyAsync(
        LspWorkspaceEdit edit,
        Func<string, TextDocument?> resolveOpenDocument,
        FileService fileService,
        Func<string, Task>? openFileAsync = null,
        string? workspaceRoot = null,
        Action<string, string>? onFileRenamed = null,
        Action<string>? onFileDeleted = null)
    {
        var pathError = ValidatePathsUnderWorkspace(edit, workspaceRoot);
        if (pathError != null)
        {
            return new LspApplyEditResult
            {
                Errors = [pathError]
            };
        }

        var errors = new List<string>();
        var docs = 0;
        var edits = 0;
        var resources = 0;

        foreach (var op in edit.ResourceOperations)
        {
            try
            {
                var applied = await ApplyResourceOperationAsync(
                    op,
                    fileService,
                    onFileRenamed,
                    onFileDeleted);
                if (applied)
                    resources++;
            }
            catch (Exception ex)
            {
                errors.Add(ex.Message);
                return new LspApplyEditResult
                {
                    DocumentsTouched = docs,
                    EditsApplied = edits,
                    ResourceOperationsApplied = resources,
                    Errors = errors
                };
            }
        }

        foreach (var docEdit in edit.DocumentEdits)
        {
            var path = LspNavigationParser.TryUriToLocalPath(docEdit.Uri);
            if (path == null)
            {
                errors.Add($"Unsupported URI: {docEdit.Uri}");
                continue;
            }

            var ordered = docEdit.Edits
                .OrderByDescending(e => e.StartLine)
                .ThenByDescending(e => e.StartCharacter)
                .ToList();

            var openDoc = resolveOpenDocument(path);
            if (openDoc != null)
            {
                try
                {
                    ApplyToDocument(openDoc, ordered);
                    edits += ordered.Count;
                    docs++;
                }
                catch (Exception ex)
                {
                    errors.Add($"{Path.GetFileName(path)}: {ex.Message}");
                }

                continue;
            }

            if (!File.Exists(path))
            {
                errors.Add($"Missing file: {path}");
                continue;
            }

            try
            {
                var snapshot = fileService.ReadFile(path);
                var document = new TextDocument(snapshot.Text);
                ApplyToDocument(document, ordered);
                await fileService.WriteFileAsync(
                    path,
                    document.Text,
                    snapshot.Encoding,
                    snapshot.HasBom,
                    snapshot.LineEnding);
                edits += ordered.Count;
                docs++;
                if (openFileAsync != null)
                    await openFileAsync(path);
            }
            catch (Exception ex)
            {
                errors.Add($"{Path.GetFileName(path)}: {ex.Message}");
            }
        }

        return new LspApplyEditResult
        {
            DocumentsTouched = docs + resources,
            EditsApplied = edits,
            ResourceOperationsApplied = resources,
            Errors = errors
        };
    }

    public static void ApplyToDocument(TextDocument document, IReadOnlyList<LspTextEdit> editsNewestFirst)
    {
        foreach (var edit in editsNewestFirst)
        {
            var start = OffsetAt(document, edit.StartLine, edit.StartCharacter);
            var end = OffsetAt(document, edit.EndLine, edit.EndCharacter);
            var length = Math.Max(0, end - start);
            document.Replace(start, length, edit.NewText ?? "");
        }
    }

    /// <summary>
    /// Returns an error message when any path in the edit falls outside
    /// <paramref name="workspaceRoot"/>; null when the edit is allowed.
    /// </summary>
    public static string? ValidatePathsUnderWorkspace(LspWorkspaceEdit edit, string? workspaceRoot)
    {
        if (string.IsNullOrWhiteSpace(workspaceRoot))
            return null;

        foreach (var path in EnumerateLocalPaths(edit))
        {
            if (!IsPathUnderRoot(path, workspaceRoot))
                return $"Path outside workspace: {path}";
        }

        return null;
    }

    public static bool IsPathUnderRoot(string path, string workspaceRoot)
    {
        var full = Path.GetFullPath(path);
        var root = Path.GetFullPath(workspaceRoot);
        var rootTrimmed = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.Equals(full, rootTrimmed, StringComparison.OrdinalIgnoreCase))
            return true;

        var prefix = rootTrimmed + Path.DirectorySeparatorChar;
        return full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<string> EnumerateLocalPaths(LspWorkspaceEdit edit)
    {
        foreach (var op in edit.ResourceOperations)
        {
            foreach (var uri in new[] { op.Uri, op.OldUri, op.NewUri })
            {
                if (string.IsNullOrWhiteSpace(uri))
                    continue;
                var path = LspNavigationParser.TryUriToLocalPath(uri);
                if (path != null)
                    yield return path;
            }
        }

        foreach (var docEdit in edit.DocumentEdits)
        {
            var path = LspNavigationParser.TryUriToLocalPath(docEdit.Uri);
            if (path != null)
                yield return path;
        }
    }

    private static async Task<bool> ApplyResourceOperationAsync(
        LspResourceOperation op,
        FileService fileService,
        Action<string, string>? onFileRenamed,
        Action<string>? onFileDeleted)
    {
        switch (op.Kind)
        {
            case LspResourceOperationKind.Create:
            {
                var path = LspNavigationParser.TryUriToLocalPath(op.Uri)
                    ?? throw new InvalidOperationException($"Unsupported URI: {op.Uri}");
                await fileService.CreateEmptyFileAsync(path, op.Overwrite, op.IgnoreIfExists);
                return true;
            }
            case LspResourceOperationKind.Rename:
            {
                var oldPath = LspNavigationParser.TryUriToLocalPath(op.OldUri)
                    ?? throw new InvalidOperationException($"Unsupported URI: {op.OldUri}");
                var newPath = LspNavigationParser.TryUriToLocalPath(op.NewUri)
                    ?? throw new InvalidOperationException($"Unsupported URI: {op.NewUri}");
                fileService.RenameFile(oldPath, newPath, op.Overwrite, op.IgnoreIfExists);
                onFileRenamed?.Invoke(oldPath, newPath);
                return true;
            }
            case LspResourceOperationKind.Delete:
            {
                var path = LspNavigationParser.TryUriToLocalPath(op.Uri)
                    ?? throw new InvalidOperationException($"Unsupported URI: {op.Uri}");
                fileService.DeletePath(path, op.Recursive, op.IgnoreIfNotExists);
                onFileDeleted?.Invoke(path);
                return true;
            }
            default:
                return false;
        }
    }

    private static int OffsetAt(TextDocument document, int line0, int character0)
    {
        var lineNumber = Math.Clamp(line0 + 1, 1, document.LineCount);
        var line = document.GetLineByNumber(lineNumber);
        var col = Math.Clamp(character0, 0, line.Length);
        return line.Offset + col;
    }
}
