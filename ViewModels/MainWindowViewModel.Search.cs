using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using x_pad.Services;
using x_pad.Views;

namespace x_pad.ViewModels;

public partial class MainWindowViewModel
{

    [RelayCommand]
    private async Task FindInFolder()
    {
        if (string.IsNullOrWhiteSpace(_workspace.Root))
        {
            StatusText = "Open a folder to search";
            return;
        }

        var owner = GetHostWindow();
        if (owner == null)
            return;

        var excludes = _settingsService.Current.WorkspaceExcludeNames is { Count: > 0 } names
            ? names
            : WorkspaceService.DefaultExcludeNames.ToList();
        var dialog = new FindInFolderWindow(_workspace.Root, excludes, Tabs);
        var hit = await dialog.ShowDialog<FolderFindHit?>(owner);

        foreach (var (path, text) in dialog.UpdatedOpenTabs)
        {
            var tab = Tabs.FirstOrDefault(t =>
                t.FilePath != null &&
                string.Equals(t.FilePath, path, StringComparison.OrdinalIgnoreCase));
            if (tab == null)
                continue;
            tab.Document.Replace(0, tab.Document.TextLength, text);
        }

        if (dialog.ReplaceCount > 0)
            StatusText = $"Replaced {dialog.ReplaceCount} in folder";

        if (hit == null)
            return;

        await OpenFileFromPath(hit.Path, hit.Match.Line, hit.Match.Column);
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        GetSelectedEditor()?.GoToMatch(hit.Match.Line, hit.Match.Column, hit.Match.Length);
        StatusText = $"Found in {hit.Location}";
    }

    [RelayCommand]
    private void Find()
    {
        GetSelectedEditor()?.OpenFind();
        StatusText = "Find";
    }

    [RelayCommand]
    private void FindNext()
    {
        GetSelectedEditor()?.FindNext();
        StatusText = "Find next";
    }

    [RelayCommand]
    private void FindPrevious()
    {
        GetSelectedEditor()?.FindPrevious();
        StatusText = "Find previous";
    }

    [RelayCommand]
    private void FindNextOfSelection()
    {
        var found = GetSelectedEditor()?.FindNextOfSelection() == true;
        StatusText = found ? "Find next of selection" : "No selection to find";
    }

    [RelayCommand]
    private void FindPreviousOfSelection()
    {
        var found = GetSelectedEditor()?.FindPreviousOfSelection() == true;
        StatusText = found ? "Find previous of selection" : "No selection to find";
    }

    [RelayCommand]
    private void FindInSelection()
    {
        var editor = GetSelectedEditor();
        if (editor == null)
            return;

        var wasOn = editor.IsFindInSelection;
        var ok = editor.TryToggleFindInSelection();
        if (!wasOn && !ok)
        {
            StatusText = "Select text to find in selection";
            return;
        }

        if (editor.IsFindInSelection)
        {
            editor.OpenFind();
            StatusText = "Find in selection";
        }
        else
        {
            StatusText = "Find in selection off";
        }
    }

    [RelayCommand]
    private void Replace()
    {
        GetSelectedEditor()?.OpenReplace();
        StatusText = "Replace";
    }

    [RelayCommand]
    private async Task FindInOpenTabs()
    {
        var owner = GetHostWindow();
        if (owner == null)
            return;

        var dialog = new FindInOpenTabsWindow(Tabs);
        var hit = await dialog.ShowDialog<FindHit?>(owner);
        if (hit == null)
            return;

        SelectedTab = hit.Tab;
        // Let the editor bind, then jump and select the match.
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        GetSelectedEditor()?.GoToMatch(hit.Line, hit.Column, hit.MatchLength);
        StatusText = $"Found in {hit.Location}";
    }

    [RelayCommand]
    private async Task GoToLine()
    {
        if (SelectedTab == null) return;
        var owner = GetHostWindow();
        if (owner == null) return;

        var dialog = new GoToLineWindow(SelectedTab.LineNumber);
        var ok = await dialog.ShowDialog<bool>(owner);
        if (ok && dialog.LineNumber is int line)
        {
            GetSelectedEditor()?.GoToLine(line);
            StatusText = $"Line {line}";
        }
    }
}
