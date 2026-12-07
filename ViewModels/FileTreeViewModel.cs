using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using x_pad.Services;

namespace x_pad.ViewModels;

public partial class FileTreeViewModel : ViewModelBase
{
    private readonly WorkspaceService _workspace;
    private readonly Func<IReadOnlyList<string>> _excludeNames;
    private readonly FileService _fileService = new();

    public FileTreeViewModel(WorkspaceService workspace, Func<IReadOnlyList<string>> excludeNames)
    {
        _workspace = workspace;
        _excludeNames = excludeNames;
        _workspace.Changed += (_, _) => Reload();
        Reload();
    }

    public ObservableCollection<FileTreeNode> Roots { get; } = new();

    [ObservableProperty]
    private string? rootPath;

    [ObservableProperty]
    private FileTreeNode? selectedNode;

    [ObservableProperty]
    private FileTreeNode? pendingSource;

    public bool HasWorkspace =>
        !string.IsNullOrWhiteSpace(RootPath) && Directory.Exists(RootPath);

    public void Reload()
    {
        Roots.Clear();
        RootPath = _workspace.Root;
        OnPropertyChanged(nameof(HasWorkspace));
        if (string.IsNullOrWhiteSpace(RootPath) || !Directory.Exists(RootPath))
            return;

        var root = new FileTreeNode(
            RootPath,
            Path.GetFileName(RootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
                is { Length: > 0 } name
                ? name
                : RootPath,
            isDirectory: true,
            LoadChildren);
        root.IsExpanded = true;
        Roots.Add(root);
    }

    private IEnumerable<FileTreeNode> LoadChildren(FileTreeNode parent)
    {
        var excludes = new HashSet<string>(_excludeNames(), StringComparer.OrdinalIgnoreCase);
        IEnumerable<string> dirs;
        IEnumerable<string> files;
        try
        {
            dirs = Directory.EnumerateDirectories(parent.Path);
            files = Directory.EnumerateFiles(parent.Path);
        }
        catch
        {
            yield break;
        }

        foreach (var dir in dirs.OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            var name = Path.GetFileName(dir);
            if (excludes.Contains(name))
                continue;
            yield return new FileTreeNode(dir, name, isDirectory: true, LoadChildren);
        }

        foreach (var file in files.OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var name = Path.GetFileName(file);
            yield return new FileTreeNode(file, name, isDirectory: false);
        }
    }

    private FileTreeNode? ParentOf(FileTreeNode node)
    {
        if (string.IsNullOrWhiteSpace(RootPath))
            return null;
        if (node.Path.Equals(RootPath, StringComparison.OrdinalIgnoreCase))
            return null;
        var parentPath = Path.GetDirectoryName(node.Path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (string.IsNullOrWhiteSpace(parentPath))
            return null;
        // find in tree
        return FindNode(parentPath);
    }

    private FileTreeNode? FindNode(string path)
    {
        foreach (var root in Roots)
        {
            var found = FindNodeRecursive(root, path);
            if (found != null)
                return found;
        }
        return null;
    }

    private static FileTreeNode? FindNodeRecursive(FileTreeNode node, string path)
    {
        if (node.Path.Equals(path, StringComparison.OrdinalIgnoreCase))
            return node;
        if (node.Children == null)
            return null;
        foreach (var c in node.Children)
        {
            var r = FindNodeRecursive(c, path);
            if (r != null)
                return r;
        }
        return null;
    }

    private void EnsureRootSafety(string path)
    {
        if (RootPath == null || !FileService.IsInsideRoot(RootPath, path))
            throw new InvalidOperationException("Path is outside the workspace root.");
    }

    [RelayCommand]
    private void NewFile(FileTreeNode? node)
    {
        var parent = node != null && node.IsDirectory ? node : (node == null ? null : ParentOf(node));
        var dir = parent?.Path ?? RootPath;
        if (string.IsNullOrWhiteSpace(dir))
            return;
        EnsureRootSafety(dir);
        var name = "NewFile.txt";
        var target = Path.Combine(dir, name);
        int i = 1;
        while (File.Exists(target) || Directory.Exists(target))
        {
            target = Path.Combine(dir, $"NewFile{i}.txt");
            i++;
        }
        _fileService.CreateEmptyFileAsync(target, overwrite: false, ignoreIfExists: false).GetAwaiter().GetResult();
        if (parent != null)
            parent.IsExpanded = true;
        Reload();
    }

    [RelayCommand]
    private void NewFolder(FileTreeNode? node)
    {
        var parent = node != null && node.IsDirectory ? node : (node == null ? null : ParentOf(node));
        var dir = parent?.Path ?? RootPath;
        if (string.IsNullOrWhiteSpace(dir))
            return;
        EnsureRootSafety(dir);
        var target = Path.Combine(dir, "NewFolder");
        int i = 1;
        while (Directory.Exists(target) || File.Exists(target))
        {
            target = Path.Combine(dir, $"NewFolder{i}");
            i++;
        }
        _fileService.CreateDirectory(target);
        if (parent != null)
            parent.IsExpanded = true;
        Reload();
    }

    [RelayCommand]
    private async Task Rename(FileTreeNode? node)
    {
        if (node == null || string.IsNullOrWhiteSpace(RootPath))
            return;
        EnsureRootSafety(node.Path);
        // Simple rename: append " (renamed)" suffix to avoid UI prompt dependency.
        // Real rename-with-prompt is handled by the view via a future dialog; keep service call here.
        var parent = Path.GetDirectoryName(node.Path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (string.IsNullOrWhiteSpace(parent))
            return;
        var ext = Path.GetExtension(node.Path);
        var baseName = Path.GetFileNameWithoutExtension(node.Path);
        var newName = baseName + " (renamed)" + ext;
        var newPath = Path.Combine(parent, newName);
        int i = 1;
        while (File.Exists(newPath) || Directory.Exists(newPath))
        {
            newName = $"{baseName} (renamed {i}){ext}";
            newPath = Path.Combine(parent, newName);
            i++;
        }
        if (node.IsDirectory)
            _fileService.MovePath(node.Path, newPath, overwrite: false);
        else
            _fileService.RenameFile(node.Path, newPath, overwrite: false, ignoreIfExists: false);
        Reload();
        await Task.CompletedTask;
    }

    [RelayCommand]
    private void Delete(FileTreeNode? node)
    {
        if (node == null || string.IsNullOrWhiteSpace(RootPath))
            return;
        if (node.Path.Equals(RootPath, StringComparison.OrdinalIgnoreCase))
            return;
        EnsureRootSafety(node.Path);
        _fileService.DeleteToRecycleBin(node.Path);
        Reload();
    }

    [ObservableProperty]
    private bool pendingIsMove;

    [RelayCommand]
    private void Move(FileTreeNode? node)
    {
        if (node == null)
            return;
        PendingSource = node;
        PendingIsMove = true;
    }

    [RelayCommand]
    private void Copy(FileTreeNode? node)
    {
        if (node == null)
            return;
        PendingSource = node;
        PendingIsMove = false;
    }

    [RelayCommand]
    private void Paste(FileTreeNode? node)
    {
        if (PendingSource == null || string.IsNullOrWhiteSpace(RootPath))
            return;
        var parent = node != null && node.IsDirectory ? node : (node == null ? null : ParentOf(node));
        var dir = parent?.Path ?? RootPath;
        if (string.IsNullOrWhiteSpace(dir))
            return;
        EnsureRootSafety(dir);
        EnsureRootSafety(PendingSource.Path);
        var name = Path.GetFileName(PendingSource.Path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var target = Path.Combine(dir, name);
        int i = 1;
        while (File.Exists(target) || Directory.Exists(target))
        {
            var ext = Path.GetExtension(name);
            var baseName = Path.GetFileNameWithoutExtension(name);
            target = Path.Combine(dir, $"{baseName} ({i}){ext}");
            i++;
        }
        if (PendingSource.IsDirectory)
        {
            if (PendingIsMove)
                _fileService.MovePath(PendingSource.Path, target, overwrite: false);
            else
                _fileService.CopyPath(PendingSource.Path, target, overwrite: false);
        }
        else
        {
            if (PendingIsMove)
                _fileService.MovePath(PendingSource.Path, target, overwrite: false);
            else
                _fileService.CopyPath(PendingSource.Path, target, overwrite: false);
        }
        PendingSource = null;
        if (parent != null)
            parent.IsExpanded = true;
        Reload();
    }

    [RelayCommand]
    private void Refresh()
    {
        Reload();
    }
}
