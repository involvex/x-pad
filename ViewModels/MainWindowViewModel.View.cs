using CommunityToolkit.Mvvm.Input;

namespace x_pad.ViewModels;

public partial class MainWindowViewModel
{

    [RelayCommand]
    private void ToggleExplorer()
    {
        if (_workspace.Root == null)
        {
            if (!TryOpenExplorerFolder())
                return;

            IsExplorerVisible = true;
            return;
        }

        IsExplorerVisible = !IsExplorerVisible;
    }

    [RelayCommand]
    private void ToggleWordWrap()
    {
        if (SelectedTab == null)
            return;

        SelectedTab.WordWrap = !SelectedTab.WordWrap;
        StatusText = SelectedTab.WordWrap ? "Word Wrap: On (this tab)" : "Word Wrap: Off (this tab)";
    }

    [RelayCommand]
    private void ToggleReadOnly()
    {
        if (SelectedTab == null)
            return;

        SelectedTab.IsReadOnly = !SelectedTab.IsReadOnly;
        GetSelectedEditor()?.RefreshEditorOptions();
        StatusText = SelectedTab.IsReadOnly ? "Read-only: On" : "Read-only: Off";
    }

    [RelayCommand]
    private void ToggleWhitespace()
    {
        ShowWhitespace = !ShowWhitespace;
    }

    [RelayCommand]
    private void ToggleDarkMode() => SetTheme("Dark");

    [RelayCommand]
    private void ToggleLightMode() => SetTheme("Light");

    [RelayCommand]
    private void ToggleSystemTheme() => SetTheme("System");

    [RelayCommand]
    private void ToggleMonokaiTheme() => SetTheme("Monokai");

    [RelayCommand]
    private void ToggleHackerTheme() => SetTheme("Hacker");

    [RelayCommand]
    private void ToggleAmoledTheme() => SetTheme("Amoled");

    [RelayCommand]
    private void ToggleGithubTheme() => SetTheme("Github");

    [RelayCommand]
    private void NextTab()
    {
        if (Tabs.Count == 0) return;
        var index = SelectedTab == null ? 0 : Tabs.IndexOf(SelectedTab);
        SelectedTab = Tabs[(index + 1) % Tabs.Count];
    }

    [RelayCommand]
    private void PreviousTab()
    {
        if (Tabs.Count == 0) return;
        var index = SelectedTab == null ? 0 : Tabs.IndexOf(SelectedTab);
        SelectedTab = Tabs[(index - 1 + Tabs.Count) % Tabs.Count];
    }

    [RelayCommand]
    private void MoveTabLeft()
    {
        if (SelectedTab == null || Tabs.Count < 2)
            return;
        var index = Tabs.IndexOf(SelectedTab);
        if (index <= 0)
            return;
        Tabs.Move(index, index - 1);
        SaveSession();
        SetTransientStatus("Moved tab left");
    }

    [RelayCommand]
    private void MoveTabRight()
    {
        if (SelectedTab == null || Tabs.Count < 2)
            return;
        var index = Tabs.IndexOf(SelectedTab);
        if (index < 0 || index >= Tabs.Count - 1)
            return;
        Tabs.Move(index, index + 1);
        SaveSession();
        SetTransientStatus("Moved tab right");
    }

    [RelayCommand]
    private void FoldAll()
    {
        GetSelectedEditor()?.FoldAll();
        StatusText = "Folded all";
    }

    [RelayCommand]
    private void UnfoldAll()
    {
        GetSelectedEditor()?.UnfoldAll();
        StatusText = "Unfolded all";
    }

    [RelayCommand]
    private void ToggleTerminal()
    {
        IsTerminalVisible = !IsTerminalVisible;
    }

    [RelayCommand]
    private void ToggleAiDebug()
    {
        IsDebugVisible = !IsDebugVisible;
        if (IsDebugVisible)
            _settingsService.Update(s => s.AiDebugMode = true);
        Services.Ai.AiDebugLog.Shared.Enabled = IsDebugVisible || _settingsService.Current.AiDebugMode;
    }

    [RelayCommand]
    private void ToggleProblems()
    {
        IsProblemsVisible = !IsProblemsVisible;
    }

    [RelayCommand]
    private void ToggleSplitVertical()
    {
        if (SelectedTab == null) return;
        if (SelectedTab.IsSplit && SelectedTab.SplitVertical)
        {
            SelectedTab.IsSplit = false;
            StatusText = "Split: Off";
            NotifySplitProperties();
            return;
        }

        SelectedTab.SplitVertical = true;
        SelectedTab.IsSplit = true;
        StatusText = "Split: Vertical";
        NotifySplitProperties();
    }

    [RelayCommand]
    private void ToggleSplitHorizontal()
    {
        if (SelectedTab == null) return;
        if (SelectedTab.IsSplit && !SelectedTab.SplitVertical)
        {
            SelectedTab.IsSplit = false;
            StatusText = "Split: Off";
            NotifySplitProperties();
            return;
        }

        SelectedTab.SplitVertical = false;
        SelectedTab.IsSplit = true;
        StatusText = "Split: Horizontal";
        NotifySplitProperties();
    }

    [RelayCommand]
    private void ZoomIn()
    {
        GetSelectedEditor()?.ZoomBy(1);
        StatusText = $"Zoom: {SelectedTab?.FontSize:0}px";
    }

    [RelayCommand]
    private void ZoomOut()
    {
        GetSelectedEditor()?.ZoomBy(-1);
        StatusText = $"Zoom: {SelectedTab?.FontSize:0}px";
    }

    [RelayCommand]
    private void ZoomReset()
    {
        GetSelectedEditor()?.ResetZoom();
        StatusText = "Zoom: 13px";
    }

    [RelayCommand]
    private void ToggleAlwaysOnTop()
    {
        AlwaysOnTop = !AlwaysOnTop;
    }

    private void SetTheme(string theme) => ApplyTheme(theme);
}
