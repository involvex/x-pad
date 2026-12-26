using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.Input;
using x_pad.Services;
using x_pad.Views;

namespace x_pad.ViewModels;

public partial class MainWindowViewModel
{
    [RelayCommand]
    private async Task CompareWithSaved()
    {
        var tab = SelectedTab;
        if (tab == null)
        {
            StatusText = "No document to compare";
            return;
        }

        if (string.IsNullOrWhiteSpace(tab.FilePath) || tab.SourceBytes == null)
        {
            StatusText = "Save the file to compare with the saved copy";
            return;
        }

        if (DiffService.ExceedsCompareLimit(tab.SourceBytes.LongLength) ||
            DiffService.ExceedsCompareLimit(tab.Document.Text))
        {
            StatusText = "Compare skipped: file is larger than 8 MB";
            return;
        }

        string savedText;
        try
        {
            (_, _, savedText) = FileService.DecodeWith(tab.SourceBytes, tab.TextEncoding, tab.HasBom);
        }
        catch (Exception ex)
        {
            StatusText = $"Could not decode saved copy: {ex.Message}";
            return;
        }

        var savedTitle = Path.GetFileName(tab.FilePath) + " (saved)";
        var bufferTitle = tab.BaseTitle + " (buffer)";
        await ShowDiffAsync(savedTitle, savedText, bufferTitle, tab.Document.Text);
    }

    [RelayCommand]
    private async Task CompareFiles()
    {
        var owner = GetHostWindow();
        if (owner == null)
            return;

        var leftPath = await PickCompareFileAsync(owner, "Compare — first file");
        if (leftPath == null)
            return;

        var rightPath = await PickCompareFileAsync(owner, "Compare — second file");
        if (rightPath == null)
            return;

        FileSnapshotPair pair;
        try
        {
            pair = await ReadComparePairAsync(leftPath, rightPath);
        }
        catch (Exception ex)
        {
            StatusText = $"Compare failed: {ex.Message}";
            return;
        }

        if (pair.Error != null)
        {
            StatusText = pair.Error;
            return;
        }

        await ShowDiffAsync(
            Path.GetFileName(leftPath),
            pair.LeftText!,
            Path.GetFileName(rightPath),
            pair.RightText!);
    }

    private async Task ShowDiffAsync(string leftTitle, string leftText, string rightTitle, string rightText)
    {
        var owner = GetHostWindow();
        if (owner == null)
            return;

        StatusText = "Comparing…";
        DiffResult result;
        try
        {
            result = await Task.Run(() => DiffService.Compare(leftText, rightText, leftTitle, rightTitle));
        }
        catch (Exception ex)
        {
            StatusText = ex.Message;
            return;
        }

        var vm = new DiffViewModel(leftTitle, rightTitle, result);
        var dialog = new DiffWindow(vm);
        await dialog.ShowDialog(owner);
        StatusText = result.Identical
            ? "Files are identical"
            : $"{result.ChangeCount} changed line(s)";
    }

    private static async Task<string?> PickCompareFileAsync(MainWindow owner, string title)
    {
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false
        });

        if (files.Count == 0)
            return null;

        var path = files[0].Path.LocalPath;
        return string.IsNullOrWhiteSpace(path) ? null : path;
    }

    private async Task<FileSnapshotPair> ReadComparePairAsync(string leftPath, string rightPath)
    {
        var left = await _fileService.ReadFileAsync(leftPath);
        var right = await _fileService.ReadFileAsync(rightPath);
        if (left.IsLargeFile || right.IsLargeFile ||
            DiffService.ExceedsCompareLimit(left.Text) ||
            DiffService.ExceedsCompareLimit(right.Text))
        {
            return new FileSnapshotPair { Error = "Compare skipped: file is larger than 8 MB" };
        }

        return new FileSnapshotPair { LeftText = left.Text, RightText = right.Text };
    }

    private sealed class FileSnapshotPair
    {
        public string? LeftText { get; init; }
        public string? RightText { get; init; }
        public string? Error { get; init; }
    }
}
