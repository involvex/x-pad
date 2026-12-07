using x_pad.Services;
using x_pad.ViewModels;

namespace x_pad.Tests;

public class FileTreeViewModelTests
{
    private static (string Dir, WorkspaceService Ws, FileTreeViewModel Vm) CreateWorkspace()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xpad-ft-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var ws = new WorkspaceService();
        Assert.True(ws.TryOpen(dir));
        var vm = new FileTreeViewModel(ws, () => WorkspaceService.DefaultExcludeNames);
        return (dir, ws, vm);
    }

    private static void Cleanup(string dir)
    {
        try
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
        catch
        {
            // best-effort; recycle-bin deletes may already have removed entries
        }
    }

    [Fact]
    public void NewFile_creates_file_under_root()
    {
        var (dir, _, vm) = CreateWorkspace();
        try
        {
            var root = Assert.Single(vm.Roots);
            vm.NewFileCommand.Execute(root);

            var created = Path.Combine(dir, "NewFile.txt");
            Assert.True(File.Exists(created));
            Assert.True(vm.HasWorkspace);
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void NewFolder_creates_directory_under_root()
    {
        var (dir, _, vm) = CreateWorkspace();
        try
        {
            var root = Assert.Single(vm.Roots);
            vm.NewFolderCommand.Execute(root);

            Assert.True(Directory.Exists(Path.Combine(dir, "NewFolder")));
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public async Task Rename_renames_file_with_suffix()
    {
        var (dir, _, vm) = CreateWorkspace();
        try
        {
            var file = Path.Combine(dir, "notes.txt");
            await File.WriteAllTextAsync(file, "hi");
            vm.Reload();
            var root = Assert.Single(vm.Roots);
            root.EnsureChildren();
            var node = Assert.Single(root.Children!, n => n.Name == "notes.txt");

            await vm.RenameCommand.ExecuteAsync(node);

            Assert.False(File.Exists(file));
            Assert.True(File.Exists(Path.Combine(dir, "notes (renamed).txt")));
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void Delete_removes_file()
    {
        var (dir, _, vm) = CreateWorkspace();
        try
        {
            var file = Path.Combine(dir, "gone.txt");
            File.WriteAllText(file, "x");
            vm.Reload();
            var root = Assert.Single(vm.Roots);
            root.EnsureChildren();
            var node = Assert.Single(root.Children!, n => n.Name == "gone.txt");

            vm.DeleteCommand.Execute(node);

            Assert.False(File.Exists(file));
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void Copy_then_Paste_duplicates_file()
    {
        var (dir, _, vm) = CreateWorkspace();
        try
        {
            var srcDir = Path.Combine(dir, "src");
            var dstDir = Path.Combine(dir, "dst");
            Directory.CreateDirectory(srcDir);
            Directory.CreateDirectory(dstDir);
            var file = Path.Combine(srcDir, "a.txt");
            File.WriteAllText(file, "copy-me");
            vm.Reload();

            var root = Assert.Single(vm.Roots);
            root.EnsureChildren();
            var srcNode = Assert.Single(root.Children!, n => n.Name == "src");
            srcNode.EnsureChildren();
            var fileNode = Assert.Single(srcNode.Children!, n => n.Name == "a.txt");
            var dstNode = Assert.Single(root.Children!, n => n.Name == "dst");

            vm.CopyCommand.Execute(fileNode);
            Assert.False(vm.PendingIsMove);
            vm.PasteCommand.Execute(dstNode);

            Assert.True(File.Exists(file));
            Assert.True(File.Exists(Path.Combine(dstDir, "a.txt")));
            Assert.Null(vm.PendingSource);
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void Move_then_Paste_relocates_file()
    {
        var (dir, _, vm) = CreateWorkspace();
        try
        {
            var srcDir = Path.Combine(dir, "src");
            var dstDir = Path.Combine(dir, "dst");
            Directory.CreateDirectory(srcDir);
            Directory.CreateDirectory(dstDir);
            var file = Path.Combine(srcDir, "a.txt");
            File.WriteAllText(file, "move-me");
            vm.Reload();

            var root = Assert.Single(vm.Roots);
            root.EnsureChildren();
            var srcNode = Assert.Single(root.Children!, n => n.Name == "src");
            srcNode.EnsureChildren();
            var fileNode = Assert.Single(srcNode.Children!, n => n.Name == "a.txt");
            var dstNode = Assert.Single(root.Children!, n => n.Name == "dst");

            vm.MoveCommand.Execute(fileNode);
            Assert.True(vm.PendingIsMove);
            vm.PasteCommand.Execute(dstNode);

            Assert.False(File.Exists(file));
            Assert.True(File.Exists(Path.Combine(dstDir, "a.txt")));
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void LoadChildren_skips_excluded_directories()
    {
        var (dir, _, vm) = CreateWorkspace();
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, "src"));
            Directory.CreateDirectory(Path.Combine(dir, "node_modules"));
            Directory.CreateDirectory(Path.Combine(dir, ".git"));
            File.WriteAllText(Path.Combine(dir, "readme.md"), "x");
            vm.Reload();

            var root = Assert.Single(vm.Roots);
            root.EnsureChildren();
            var names = root.Children!.Select(n => n.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            Assert.Contains("src", names);
            Assert.Contains("readme.md", names);
            Assert.DoesNotContain("node_modules", names);
            Assert.DoesNotContain(".git", names);
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void NewFile_outside_workspace_throws()
    {
        var (dir, _, vm) = CreateWorkspace();
        try
        {
            var outside = new FileTreeNode(
                Path.Combine(Path.GetTempPath(), "xpad-outside-" + Guid.NewGuid().ToString("N")),
                "outside",
                isDirectory: true);
            Assert.Throws<InvalidOperationException>(() => vm.NewFileCommand.Execute(outside));
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void Refresh_reloads_disk_changes()
    {
        var (dir, _, vm) = CreateWorkspace();
        try
        {
            var root = Assert.Single(vm.Roots);
            root.EnsureChildren();
            Assert.Empty(root.Children!);

            File.WriteAllText(Path.Combine(dir, "late.txt"), "x");
            vm.RefreshCommand.Execute(null);

            root = Assert.Single(vm.Roots);
            root.EnsureChildren();
            Assert.Contains(root.Children!, n => n.Name == "late.txt");
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void Delete_does_not_remove_workspace_root()
    {
        var (dir, _, vm) = CreateWorkspace();
        try
        {
            var root = Assert.Single(vm.Roots);
            vm.DeleteCommand.Execute(root);
            Assert.True(Directory.Exists(dir));
        }
        finally
        {
            Cleanup(dir);
        }
    }
}
