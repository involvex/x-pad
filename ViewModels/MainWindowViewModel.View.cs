using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.Input;
using x_pad.Services;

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
        // Pinned tabs stay inside the pinned group; unpinned tabs stay outside it.
        var minIndex = SelectedTab.IsPinned ? 0 : Tabs.Count(t => t.IsPinned);
        if (index - 1 < minIndex)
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
        var maxIndex = SelectedTab.IsPinned ? Tabs.Count(t => t.IsPinned) - 1 : Tabs.Count - 1;
        if (index + 1 > maxIndex)
            return;
        Tabs.Move(index, index + 1);
        SaveSession();
        SetTransientStatus("Moved tab right");
    }

    private static DocumentViewModel? ResolvePinTarget(object? parameter, DocumentViewModel? selected) =>
        parameter as DocumentViewModel ?? selected;

    [RelayCommand]
    private void PinTab(object? parameter)
    {
        var tab = ResolvePinTarget(parameter, SelectedTab);
        if (tab == null || tab.IsPinned)
            return;
        tab.IsPinned = true;
        var index = Tabs.IndexOf(tab);
        var pinnedCount = Tabs.Count(t => t.IsPinned);
        // Move to end of pinned group (pinnedCount includes this tab).
        var target = Math.Max(0, pinnedCount - 1);
        if (index >= 0 && index != target)
            Tabs.Move(index, target);
        SaveSession();
        SetTransientStatus($"Pinned {tab.BaseTitle}");
    }

    [RelayCommand]
    private void UnpinTab(object? parameter)
    {
        var tab = ResolvePinTarget(parameter, SelectedTab);
        if (tab == null || !tab.IsPinned)
            return;
        tab.IsPinned = false;
        var index = Tabs.IndexOf(tab);
        var pinnedCount = Tabs.Count(t => t.IsPinned);
        // Move to start of unpinned group.
        if (index >= 0 && index != pinnedCount)
            Tabs.Move(index, pinnedCount);
        SaveSession();
        SetTransientStatus($"Unpinned {tab.BaseTitle}");
    }

    [RelayCommand]
    private void TogglePinTab(object? parameter)
    {
        var tab = ResolvePinTarget(parameter, SelectedTab);
        if (tab == null)
            return;
        if (tab.IsPinned)
            UnpinTab(tab);
        else
            PinTab(tab);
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
        SelectedTab.Split.ToggleVertical();
        StatusText = SelectedTab.IsSplit ? "Split: Vertical" : "Split: Off";
        NotifySplitProperties();
    }

    [RelayCommand]
    private void ToggleSplitHorizontal()
    {
        if (SelectedTab == null) return;
        SelectedTab.Split.ToggleHorizontal();
        StatusText = SelectedTab.IsSplit ? "Split: Horizontal" : "Split: Off";
        NotifySplitProperties();
    }

    /// <summary>Closes the secondary split pane only; buffer, dirty state, and undo are preserved.</summary>
    [RelayCommand]
    private void CloseSplitEditor()
    {
        if (SelectedTab is not { IsSplit: true } tab)
            return;

        tab.Split.ClosePane(tab.Split.ActivePane);
        StatusText = "Split: Off";
        NotifySplitProperties();
    }

    [RelayCommand]
    private void ToggleSplitSyncScroll()
    {
        if (SelectedTab == null) return;
        SelectedTab.Split.SyncScroll = !SelectedTab.Split.SyncScroll;
        StatusText = SelectedTab.Split.SyncScroll
            ? "Split sync scroll: On"
            : "Split sync scroll: Off";
        NotifySplitProperties();
    }

    [RelayCommand]
    private void ToggleSplitSyncCursor()
    {
        if (SelectedTab == null) return;
        SelectedTab.Split.SyncCursor = !SelectedTab.Split.SyncCursor;
        StatusText = SelectedTab.Split.SyncCursor
            ? "Split sync cursor: On"
            : "Split sync cursor: Off";
        NotifySplitProperties();
    }

    [RelayCommand]
    private void FocusPrimarySplitPane()
    {
        if (SelectedTab == null) return;
        SelectedTab.Split.FocusPane(SplitPane.Primary);
        GetSelectedEditor()?.FocusPrimaryPane();
    }

    [RelayCommand]
    private void FocusSecondarySplitPane()
    {
        if (SelectedTab == null) return;
        if (!SelectedTab.IsSplit)
            return;
        SelectedTab.Split.FocusPane(SplitPane.Secondary);
        GetSelectedEditor()?.FocusSecondaryPane();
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

    [RelayCommand]
    private void ApplyCustomTheme(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return;
        ApplyTheme(ThemeIds.ToCustomSetting(id));
    }

    [RelayCommand]
    private async Task ImportTheme()
    {
        var topLevel = GetHostWindow();
        if (topLevel == null)
            return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Import TextMate Theme",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("TextMate / VS Code themes")
                {
                    Patterns = ["*.tmTheme", "*.json"]
                }
            ]
        });

        if (files.Count == 0)
            return;

        try
        {
            var id = EditorThemeService.Store.Import(files[0].Path.LocalPath);
            RefreshCustomThemes();
            ApplyTheme(ThemeIds.ToCustomSetting(id));
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            SetTransientStatus("Theme import failed: " + ex.Message);
        }
    }
}
