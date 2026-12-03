using System.Text.Json.Nodes;
using AvaloniaEdit.Document;
using x_pad.Services;
using x_pad.Services.Lsp;

namespace x_pad.Tests;

public class LspWorkspaceEditResourceTests
{
    [Fact]
    public async Task ApplyAsync_creates_empty_file_via_FileService()
    {
        var root = CreateTempDir();
        try
        {
            var path = Path.Combine(root, "created.ts");
            var edit = Parse("""
                {
                  "documentChanges":[
                    {"kind":"create","uri":__URI__}
                  ]
                }
                """.Replace("__URI__", ToJsonUri(path)));

            var result = await LspWorkspaceEditApplier.ApplyAsync(
                edit,
                _ => null,
                new FileService(),
                workspaceRoot: root);

            Assert.Empty(result.Errors);
            Assert.Equal(1, result.ResourceOperationsApplied);
            Assert.True(File.Exists(path));
            Assert.Equal("", File.ReadAllText(path));
        }
        finally
        {
            TryDeleteDir(root);
        }
    }

    [Fact]
    public async Task ApplyAsync_create_then_text_edit_writes_content()
    {
        var root = CreateTempDir();
        try
        {
            var path = Path.Combine(root, "fresh.ts");
            var uri = ToJsonUri(path);
            var edit = Parse("""
                {
                  "documentChanges":[
                    {"kind":"create","uri":__URI__},
                    {"textDocument":{"uri":__URI__,"version":null},"edits":[{"range":{"start":{"line":0,"character":0},"end":{"line":0,"character":0}},"newText":"hello\n"}]}
                  ]
                }
                """.Replace("__URI__", uri));

            var result = await LspWorkspaceEditApplier.ApplyAsync(
                edit,
                _ => null,
                new FileService(),
                workspaceRoot: root);

            Assert.Empty(result.Errors);
            Assert.Equal(1, result.ResourceOperationsApplied);
            Assert.True(result.EditsApplied >= 1);
            Assert.Equal("hello\n", File.ReadAllText(path).Replace("\r\n", "\n"));
        }
        finally
        {
            TryDeleteDir(root);
        }
    }

    [Fact]
    public async Task ApplyAsync_renames_file_and_notifies_callback()
    {
        var root = CreateTempDir();
        try
        {
            var oldPath = Path.Combine(root, "old.ts");
            var newPath = Path.Combine(root, "new.ts");
            File.WriteAllText(oldPath, "body");

            string? renamedFrom = null;
            string? renamedTo = null;
            var edit = Parse("""
                {
                  "documentChanges":[
                    {"kind":"rename","oldUri":__OLD__,"newUri":__NEW__}
                  ]
                }
                """
                .Replace("__OLD__", ToJsonUri(oldPath))
                .Replace("__NEW__", ToJsonUri(newPath)));

            var result = await LspWorkspaceEditApplier.ApplyAsync(
                edit,
                _ => null,
                new FileService(),
                workspaceRoot: root,
                onFileRenamed: (from, to) =>
                {
                    renamedFrom = from;
                    renamedTo = to;
                });

            Assert.Empty(result.Errors);
            Assert.False(File.Exists(oldPath));
            Assert.True(File.Exists(newPath));
            Assert.Equal("body", File.ReadAllText(newPath));
            Assert.Equal(oldPath, renamedFrom);
            Assert.Equal(newPath, renamedTo);
        }
        finally
        {
            TryDeleteDir(root);
        }
    }

    [Fact]
    public async Task ApplyAsync_deletes_file_and_notifies_callback()
    {
        var root = CreateTempDir();
        try
        {
            var path = Path.Combine(root, "gone.ts");
            File.WriteAllText(path, "x");
            string? deleted = null;

            var edit = Parse("""
                {
                  "documentChanges":[
                    {"kind":"delete","uri":__URI__}
                  ]
                }
                """.Replace("__URI__", ToJsonUri(path)));

            var result = await LspWorkspaceEditApplier.ApplyAsync(
                edit,
                _ => null,
                new FileService(),
                workspaceRoot: root,
                onFileDeleted: p => deleted = p);

            Assert.Empty(result.Errors);
            Assert.False(File.Exists(path));
            Assert.Equal(path, deleted);
        }
        finally
        {
            TryDeleteDir(root);
        }
    }

    [Fact]
    public async Task ApplyAsync_rejects_path_outside_workspace_without_applying()
    {
        var root = CreateTempDir();
        var outsideRoot = CreateTempDir();
        try
        {
            var inside = Path.Combine(root, "keep.ts");
            var outside = Path.Combine(outsideRoot, "leak.ts");
            File.WriteAllText(inside, "keep");

            var edit = Parse("""
                {
                  "documentChanges":[
                    {"kind":"create","uri":__IN__},
                    {"kind":"delete","uri":__OUT__}
                  ]
                }
                """
                .Replace("__IN__", ToJsonUri(inside))
                .Replace("__OUT__", ToJsonUri(outside)));

            var result = await LspWorkspaceEditApplier.ApplyAsync(
                edit,
                _ => null,
                new FileService(),
                workspaceRoot: root);

            Assert.Single(result.Errors);
            Assert.Contains("outside workspace", result.Errors[0], StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, result.ResourceOperationsApplied);
            Assert.Equal("keep", File.ReadAllText(inside));
            Assert.False(File.Exists(outside));
        }
        finally
        {
            TryDeleteDir(root);
            TryDeleteDir(outsideRoot);
        }
    }

    [Fact]
    public async Task ApplyAsync_retargets_open_document_lookup_after_rename()
    {
        var root = CreateTempDir();
        try
        {
            var oldPath = Path.Combine(root, "a.ts");
            var newPath = Path.Combine(root, "b.ts");
            File.WriteAllText(oldPath, "foo");
            var openDoc = new TextDocument("foo");
            var currentPath = oldPath;

            var edit = Parse("""
                {
                  "documentChanges":[
                    {"kind":"rename","oldUri":__OLD__,"newUri":__NEW__},
                    {"textDocument":{"uri":__NEW__,"version":null},"edits":[{"range":{"start":{"line":0,"character":0},"end":{"line":0,"character":3}},"newText":"bar"}]}
                  ]
                }
                """
                .Replace("__OLD__", ToJsonUri(oldPath))
                .Replace("__NEW__", ToJsonUri(newPath)));

            var result = await LspWorkspaceEditApplier.ApplyAsync(
                edit,
                path => string.Equals(path, currentPath, StringComparison.OrdinalIgnoreCase) ? openDoc : null,
                new FileService(),
                workspaceRoot: root,
                onFileRenamed: (_, to) => currentPath = to);

            Assert.Empty(result.Errors);
            Assert.Equal("bar", openDoc.Text);
            Assert.Equal(newPath, currentPath);
            Assert.False(File.Exists(oldPath));
            Assert.True(File.Exists(newPath));
        }
        finally
        {
            TryDeleteDir(root);
        }
    }

    [Fact]
    public void ValidatePathsUnderWorkspace_allows_when_root_unset()
    {
        var edit = new LspWorkspaceEdit
        {
            DocumentEdits = [],
            ResourceOperations =
            [
                new LspResourceOperation
                {
                    Kind = LspResourceOperationKind.Delete,
                    Uri = "file:///C:/anywhere/file.ts"
                }
            ]
        };

        Assert.Null(LspWorkspaceEditApplier.ValidatePathsUnderWorkspace(edit, null));
    }

    [Fact]
    public void IsPathUnderRoot_rejects_sibling_prefix()
    {
        var root = Path.Combine(Path.GetTempPath(), "xpad-ws-root");
        var sibling = root + "-evil";
        Assert.False(LspWorkspaceEditApplier.IsPathUnderRoot(sibling, root));
        Assert.True(LspWorkspaceEditApplier.IsPathUnderRoot(Path.Combine(root, "a.ts"), root));
    }

    private static LspWorkspaceEdit Parse(string json)
    {
        var edit = LspCodeActionParser.ParseWorkspaceEdit(JsonNode.Parse(json));
        Assert.NotNull(edit);
        return edit!;
    }

    private static string ToJsonUri(string path) =>
        "\"" + new Uri(Path.GetFullPath(path)).AbsoluteUri + "\"";

    private static string CreateTempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xpad-lsp-res-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void TryDeleteDir(string dir)
    {
        try
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
        catch
        {
            // best-effort cleanup
        }
    }
}
