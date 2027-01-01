using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using x_pad.Models;
using x_pad.Services;
using x_pad.Views;

namespace x_pad.ViewModels;

public partial class MainWindowViewModel
{

    private void OnWorkspaceChanged(object? sender, EventArgs e)
    {
        IsExplorerVisible = _workspace.Root != null;
        OnPropertyChanged(nameof(WorkspaceRoot));
        _ = _lspManager.ResetAsync();
        SetStatusBaseline(_workspace.Root == null
            ? "Ready"
            : $"Folder: {Path.GetFileName(_workspace.Root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))}");
    }

    public bool OpenWorkspace(string path)
    {
        if (!_workspace.TryOpen(path))
            return false;

        _settingsService.Update(s => s.LastWorkspacePath = _workspace.Root);
        IsExplorerVisible = true;
        return true;
    }

    private void ScheduleStartupUpdateCheck()
    {
        if (_startupUpdateScheduled)
            return;
        _startupUpdateScheduled = true;

        if (!_settingsService.Current.CheckForUpdatesOnStartup)
            return;

        Dispatcher.UIThread.Post(async () =>
        {
            await Task.Delay(2500);
            await CheckForUpdatesAsync(interactive: false);
        });
    }

    [RelayCommand]
    private async Task OpenFolder()
    {
        var topLevel = GetHostWindow();
        if (topLevel == null) return;

        var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Open Folder",
            AllowMultiple = false
        });

        var folder = folders.FirstOrDefault();
        if (folder == null)
            return;

        if (OpenWorkspace(folder.Path.LocalPath))
            SetStatusBaseline($"Folder: {Path.GetFileName(_workspace.Root!.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))}");
        else
            SetTransientStatus("Open folder failed");
    }

    [RelayCommand]
    private void CloseFolder()
    {
        _workspace.Close();
        _settingsService.Update(s => s.LastWorkspacePath = null);
    }

    private void TryRestoreLastWorkspace()
    {
        var last = _settingsService.Current.LastWorkspacePath;
        if (string.IsNullOrWhiteSpace(last) || !Directory.Exists(last))
            return;

        OpenWorkspace(last);
    }

    private bool TryOpenExplorerFolder()
    {
        var last = _settingsService.Current.LastWorkspacePath;
        if (!string.IsNullOrWhiteSpace(last) && Directory.Exists(last))
        {
            if (OpenWorkspace(last))
            {
                SetStatusBaseline($"Folder: {Path.GetFileName(last.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))}");
                return true;
            }
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrWhiteSpace(home) || !Directory.Exists(home))
        {
            SetTransientStatus("Could not open home folder");
            return false;
        }

        if (!OpenWorkspace(home))
        {
            SetTransientStatus("Open folder failed");
            return false;
        }

        SetStatusBaseline($"Folder: {Path.GetFileName(home.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))}");
        return true;
    }

    [RelayCommand]
    private async Task OpenRecent(object? parameter)
    {
        // MenuItem may pass DataContext when CommandParameter is unset; ignore non-strings.
        if (parameter is not string path || string.IsNullOrWhiteSpace(path))
            return;
        if (!File.Exists(path))
        {
            StatusText = $"Missing: {path}";
            RemoveRecent(path);
            return;
        }
        await OpenFileFromPath(path);
    }

    [RelayCommand]
    private async Task ShowAbout()
    {
        var owner = GetHostWindow();
        if (owner == null)
            return;

        var version = typeof(App).Assembly.GetName().Version?.ToString(3) ?? "0.1.0";
        var settingsPath = AppPaths.SettingsPath;
        var sessionPath = AppPaths.SessionPath;

        var dialog = new Window
        {
            Title = "About X-Pad",
            Width = 480,
            Height = 280,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false
        };

        var ok = new Button
        {
            Content = "OK",
            Width = 90,
            IsDefault = true,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right
        };
        ok.Click += (_, _) => dialog.Close();
        DockPanel.SetDock(ok, Avalonia.Controls.Dock.Bottom);

        dialog.Content = new DockPanel
        {
            Margin = new Thickness(16),
            Children =
            {
                ok,
                new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        new TextBlock { Text = "X-Pad", FontSize = 22, FontWeight = Avalonia.Media.FontWeight.SemiBold },
                        new TextBlock { Text = $"Version {version}" },
                        new TextBlock
                        {
                            Text = "Lightweight Notepad++/Atom-style editor built with Avalonia + AvaloniaEdit.",
                            TextWrapping = Avalonia.Media.TextWrapping.Wrap
                        },
                        new TextBlock
                        {
                            Text = $"Settings: {settingsPath}",
                            FontSize = 11,
                            Opacity = 0.75,
                            TextWrapping = Avalonia.Media.TextWrapping.Wrap
                        },
                        new TextBlock
                        {
                            Text = $"Session: {sessionPath}",
                            FontSize = 11,
                            Opacity = 0.75,
                            TextWrapping = Avalonia.Media.TextWrapping.Wrap
                        }
                    }
                }
            }
        };

        await dialog.ShowDialog(owner);
    }

    [RelayCommand]
    private void ClearRecentFiles()
    {
        _settingsService.Update(s => s.RecentFiles.Clear());
        RefreshRecentFiles();
        StatusText = "Recent files cleared";
    }

    [RelayCommand]
    private async Task OpenFavorite(object? parameter)
    {
        if (parameter is not string path || string.IsNullOrWhiteSpace(path))
            return;

        if (!File.Exists(path))
        {
            RemoveFavoritePath(path);
            StatusText = "Favorite missing — removed from list";
            return;
        }

        await OpenFileFromPath(path);
    }

    [RelayCommand]
    private void ClearFavorites()
    {
        _settingsService.Update(s => s.FavoriteFiles.Clear());
        RefreshFavoriteFiles();
        StatusText = "Favorites cleared";
    }

    [RelayCommand]
    private void AddFavorite(object? parameter)
    {
        var path = ResolveTabPath(parameter);
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            StatusText = "Save the file before adding to favorites";
            return;
        }

        _settingsService.Update(s =>
        {
            s.FavoriteFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
            s.FavoriteFiles.Insert(0, path);
            var max = Math.Max(1, s.MaxFavoriteFiles);
            if (s.FavoriteFiles.Count > max)
                s.FavoriteFiles.RemoveRange(max, s.FavoriteFiles.Count - max);
        });
        RefreshFavoriteFiles();
        StatusText = $"Favorited {Path.GetFileName(path)}";
    }

    [RelayCommand]
    private void RemoveFavorite(object? parameter)
    {
        var path = ResolveTabPath(parameter);
        if (string.IsNullOrWhiteSpace(path))
        {
            StatusText = "No file path for this tab";
            return;
        }

        RemoveFavoritePath(path);
        StatusText = $"Removed from favorites: {Path.GetFileName(path)}";
    }

    private void RemoveFavoritePath(string path)
    {
        _settingsService.Update(s =>
            s.FavoriteFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase)));
        RefreshFavoriteFiles();
    }

    private void RefreshFavoriteFiles()
    {
        FavoriteMenuItems.Clear();
        foreach (var path in _settingsService.Current.FavoriteFiles)
        {
            FavoriteMenuItems.Add(new FavoriteMenuItem
            {
                Name = Path.GetFileName(path),
                Path = path
            });
        }
    }

    public void RefreshNamedSessions()
    {
        NamedSessionMenuItems.Clear();
        foreach (var name in _sessionService.ListNamedSessions())
            NamedSessionMenuItems.Add(new NamedSessionMenuItem { Name = name });
    }

    [RelayCommand]
    private async Task SaveNamedSessionAs()
    {
        var owner = GetHostWindow();
        if (owner == null)
            return;

        var name = await PromptNamedSessionNameAsync(owner);
        if (string.IsNullOrWhiteSpace(name))
            return;

        if (!SessionService.TryNormalizeSessionName(name, out var normalized, out var error))
        {
            StatusText = error ?? "Invalid session name";
            return;
        }

        var exists = false;
        try
        {
            Exception? lookupError = null;
            var lookupOk = await Task.Run(() =>
            {
                var ok = _sessionService.TryNamedSessionExists(normalized, out var found, out lookupError);
                exists = found;
                return ok;
            });
            if (!lookupOk)
            {
                if (lookupError != null)
                    CrashLog.Write(lookupError, openConsole: false);
                StatusText = "Could not save session";
                return;
            }
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex, openConsole: false);
            StatusText = "Could not save session";
            return;
        }

        var overwrite = false;
        if (exists)
        {
            if (!await ConfirmOverwriteNamedSessionAsync(owner, normalized))
            {
                StatusText = "Save session cancelled";
                return;
            }

            overwrite = true;
        }

        var captured = CaptureSessionState();
        var status = await Task.Run(() => _sessionService.TrySaveNamedSession(normalized, captured, overwrite));
        if (status == NamedSessionSaveStatus.AlreadyExists)
        {
            if (!await ConfirmOverwriteNamedSessionAsync(owner, normalized))
            {
                StatusText = "Save session cancelled";
                return;
            }

            status = await Task.Run(() => _sessionService.TrySaveNamedSession(normalized, captured, overwrite: true));
        }

        if (status == NamedSessionSaveStatus.Saved)
        {
            RefreshNamedSessions();
            StatusText = $"Saved session '{normalized}'";
        }
        else
        {
            StatusText = "Could not save session";
        }
    }

    [RelayCommand]
    private async Task OpenNamedSession(object? parameter)
    {
        var name = parameter as string ?? (parameter as NamedSessionMenuItem)?.Name;
        if (string.IsNullOrWhiteSpace(name))
            return;

        if (!SessionService.TryNormalizeSessionName(name, out var normalized, out _))
        {
            StatusText = "Invalid session name";
            return;
        }

        NamedSessionLoadResult load;
        try
        {
            load = await Task.Run(() => _sessionService.TryLoadNamedSession(normalized));
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex, openConsole: false);
            StatusText = $"Could not open session '{normalized}'";
            return;
        }

        if (load.Status == NamedSessionLoadStatus.Missing)
        {
            RefreshNamedSessions();
            StatusText = $"Session missing: {normalized}";
            return;
        }

        if (load.Status != NamedSessionLoadStatus.Ok || load.State == null)
        {
            if (load.Error != null)
                CrashLog.Write(load.Error, openConsole: false);
            StatusText = $"Could not read session '{normalized}'";
            return;
        }

        var state = load.State;
        if (!SessionService.IsUsableSessionState(state))
        {
            StatusText = $"Could not read session '{normalized}'";
            return;
        }

        if (!await ConfirmReplaceTabsAsync())
        {
            StatusText = "Open session cancelled";
            return;
        }

        DiscardCurrentTabsForNamedSessionLoad();

        _restoringSession = true;
        try
        {
            Tabs.Clear();
            SelectedTab = null;
            _untitledCount = HighestUntitledNumber(state.Tabs);
            ApplyNamedSessionWorkspace(state.WorkspaceRoot);

            var generation = ++_sessionRestoreGeneration;
            await RestoreSessionAsync(generation, state);
            SetTransientStatus($"Loaded session '{normalized}'");
            SaveSession();
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex, openConsole: false);
            StatusText = $"Could not open session '{normalized}'";
            if (Tabs.Count == 0)
                NewTab();
        }
        finally
        {
            _restoringSession = false;
        }
    }

    private void DiscardCurrentTabsForNamedSessionLoad()
    {
        foreach (var tab in Tabs.ToList())
        {
            _recoveryService.DeleteEntry(tab.RecoveryId);
            _recoverySavedVersions.Remove(tab.RecoveryId);
        }
    }

    private static int HighestUntitledNumber(IEnumerable<SessionTabState>? tabs)
    {
        if (tabs == null)
            return 0;

        var highest = 0;
        foreach (var tab in tabs)
        {
            if (tab == null || !string.IsNullOrWhiteSpace(tab.Path))
                continue;
            if (TryParseUntitledNumber(tab.Title, out var number))
                highest = Math.Max(highest, number);
        }

        return highest;
    }

    [RelayCommand]
    private async Task DeleteNamedSession()
    {
        var owner = GetHostWindow();
        if (owner == null)
            return;

        RefreshNamedSessions();
        if (NamedSessionMenuItems.Count == 0)
        {
            StatusText = "No named sessions";
            return;
        }

        await ShowDeleteNamedSessionDialogAsync(owner);
        RefreshNamedSessions();
    }

    private void ApplyNamedSessionWorkspace(string? workspaceRoot)
    {
        if (string.IsNullOrWhiteSpace(workspaceRoot))
        {
            CloseFolder();
            return;
        }

        if (Directory.Exists(workspaceRoot) && OpenWorkspace(workspaceRoot))
            return;

        CloseFolder();
        SetTransientStatus($"Session folder missing: {workspaceRoot}");
    }

    private async Task<bool> ConfirmReplaceTabsAsync()
    {
        foreach (var tab in Tabs.ToList())
        {
            if (!await ConfirmCloseAsync(tab))
                return false;
        }

        return true;
    }

    private static async Task<string?> PromptNamedSessionNameAsync(Window owner)
    {
        var dialog = new Window
        {
            Title = "Save Session As",
            Width = 420,
            Height = 180,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false
        };

        var input = new TextBox
        {
            PlaceholderText = "Session name",
            MinWidth = 280
        };
        var error = new TextBlock
        {
            Opacity = 0.8,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            IsVisible = false
        };

        string? result = null;
        var ok = new Button { Content = "Save", Width = 90, IsDefault = true };
        var cancel = new Button { Content = "Cancel", Width = 90, IsCancel = true };
        ok.Click += (_, _) =>
        {
            if (!SessionService.TryNormalizeSessionName(input.Text, out var normalized, out var message))
            {
                error.Text = message;
                error.IsVisible = true;
                return;
            }

            result = normalized;
            dialog.Close();
        };
        cancel.Click += (_, _) => dialog.Close();

        var buttons = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Children = { cancel, ok }
        };
        DockPanel.SetDock(buttons, Avalonia.Controls.Dock.Bottom);

        dialog.Content = new DockPanel
        {
            Margin = new Thickness(16),
            Children =
            {
                buttons,
                new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        new TextBlock { Text = "Name this session snapshot." },
                        input,
                        error
                    }
                }
            }
        };

        await dialog.ShowDialog(owner);
        return result;
    }

    private static async Task<bool> ConfirmOverwriteNamedSessionAsync(Window owner, string name)
    {
        var dialog = new Window
        {
            Title = "Overwrite session",
            Width = 420,
            Height = 160,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false
        };

        var confirmed = false;
        var overwrite = new Button { Content = "Overwrite", Width = 100, IsDefault = true };
        var cancel = new Button { Content = "Cancel", Width = 90, IsCancel = true };
        overwrite.Click += (_, _) =>
        {
            confirmed = true;
            dialog.Close();
        };
        cancel.Click += (_, _) => dialog.Close();

        var buttons = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Children = { cancel, overwrite }
        };
        DockPanel.SetDock(buttons, Avalonia.Controls.Dock.Bottom);

        dialog.Content = new DockPanel
        {
            Margin = new Thickness(16),
            Children =
            {
                buttons,
                new TextBlock
                {
                    Text = $"A session named '{name}' already exists. Overwrite it?",
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                }
            }
        };

        await dialog.ShowDialog(owner);
        return confirmed;
    }

    private async Task ShowDeleteNamedSessionDialogAsync(Window owner)
    {
        var dialog = new Window
        {
            Title = "Delete Named Session",
            Width = 440,
            Height = 320,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = true,
            MinWidth = 360,
            MinHeight = 240
        };

        var list = new ListBox { MinHeight = 160 };
        void Reload()
        {
            list.ItemsSource = _sessionService.ListNamedSessions();
        }

        Reload();

        var delete = new Button { Content = "Delete", Width = 90 };
        var close = new Button { Content = "Close", Width = 90, IsCancel = true, IsDefault = true };
        delete.Click += (_, _) =>
        {
            if (list.SelectedItem is not string name)
                return;

            if (_sessionService.DeleteNamedSession(name))
            {
                StatusText = $"Deleted session '{name}'";
                Reload();
                RefreshNamedSessions();
            }
            else
            {
                StatusText = $"Could not delete session '{name}'";
            }
        };
        close.Click += (_, _) => dialog.Close();

        var buttons = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Children = { delete, close }
        };
        DockPanel.SetDock(buttons, Avalonia.Controls.Dock.Bottom);

        var hint = new TextBlock
        {
            Text = "Select a named session to delete.",
            Margin = new Thickness(0, 0, 0, 8)
        };
        DockPanel.SetDock(hint, Avalonia.Controls.Dock.Top);

        dialog.Content = new DockPanel
        {
            Margin = new Thickness(16),
            Children =
            {
                buttons,
                new DockPanel
                {
                    Children = { hint, list }
                }
            }
        };

        await dialog.ShowDialog(owner);
    }

    [RelayCommand]
    private async Task OpenCommandPalette()
    {
        var owner = GetHostWindow();
        if (owner == null)
            return;

        var dialog = new CommandPaletteWindow(BuildPaletteEntries());
        var selected = await dialog.ShowDialog<PaletteEntry?>(owner);
        if (selected == null)
            return;

        await selected.InvokeAsync();
        StatusText = selected.Label;
    }

    [RelayCommand]
    private async Task OpenQuickOpen()
    {
        var owner = GetHostWindow();
        if (owner == null)
            return;

        var dialog = new CommandPaletteWindow(BuildQuickOpenEntries());
        var selected = await dialog.ShowDialog<PaletteEntry?>(owner);
        if (selected == null)
            return;

        await selected.InvokeAsync();
        StatusText = selected.Label;
    }

    private IEnumerable<PaletteEntry> BuildQuickOpenEntries()
    {
        var entries = new List<PaletteEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var tab in Tabs)
        {
            var label = tab.FilePath != null
                ? tab.FilePath
                : tab.BaseTitle;
            var path = tab.FilePath;
            entries.Add(new PaletteEntry
            {
                Label = path != null ? Path.GetFileName(path) : label,
                Shortcut = path,
                Group = "Open Tabs",
                InvokeAsync = () =>
                {
                    SelectedTab = tab;
                    return Task.CompletedTask;
                }
            });
            if (path != null)
                seen.Add(path);
        }

        foreach (var path in RecentFiles)
        {
            if (!seen.Add(path))
                continue;

            var capture = path;
            entries.Add(new PaletteEntry
            {
                Label = Path.GetFileName(capture),
                Shortcut = capture,
                Group = "Recent",
                InvokeAsync = () => OpenFileFromPath(capture)
            });
        }

        return entries;
    }

    private IEnumerable<PaletteEntry> BuildPaletteEntries()
    {
        var entries = new List<PaletteEntry>
        {
            Entry("File: New Tab", "Ctrl+N", "File", () => { NewTab(); return Task.CompletedTask; }),
            Entry("File: New Window", "Ctrl+Shift+N", "File", () => { NewWindow(); return Task.CompletedTask; }),
            Entry("File: Open…", "Ctrl+O", "File", () => OpenFile()),
            Entry("File: Open Folder…", "Ctrl+Shift+O", "File", () => OpenFolder()),
            Entry("File: Close Folder", null, "File", () => { CloseFolder(); return Task.CompletedTask; }),
            Entry("View: Toggle Explorer", null, "View", () => { ToggleExplorer(); return Task.CompletedTask; }),
            Entry("Edit: Find in Folder…", "Ctrl+Shift+H", "Edit", () => FindInFolder()),
            Entry("File: Save", "Ctrl+S", "File", () => SaveFile()),
            Entry("File: Save As…", "Ctrl+Shift+S", "File", () => SaveFileAs()),
            Entry("File: Save All", "Ctrl+Alt+S", "File", () => SaveAll()),
            Entry("File: Close Tab", "Ctrl+W", "File", () => CloseTab(SelectedTab)),
            Entry("File: Reopen Closed Tab", "Ctrl+Shift+T", "File", () => ReopenClosedTab()),
            Entry("File: Close All", null, "File", () => CloseAll()),
            Entry("File: Print…", "Ctrl+P", "File", () => Print()),
            Entry("File: Export as PDF…", null, "File", () => ExportPdf()),
            Entry("File: Copy Full Path", null, "File", () => CopyFullPath(SelectedTab)),
            Entry("File: Reveal in Explorer", null, "File", () => { RevealInExplorer(SelectedTab); return Task.CompletedTask; }),
            Entry("File: Reload from Disk", null, "File", () => ReloadFromDisk()),
            Entry("File: Compare with Saved", "Ctrl+Alt+D", "File", () => CompareWithSaved()),
            Entry("File: Compare Files…", "Ctrl+Alt+C", "File", () => CompareFiles()),
            Entry("File: Exit", "Alt+F4", "File", () => { Exit(); return Task.CompletedTask; }),

            Entry("Edit: Find…", "Ctrl+F", "Edit", () => { Find(); return Task.CompletedTask; }),
            Entry("Edit: Find Next", "F3", "Edit", () => { FindNext(); return Task.CompletedTask; }),
            Entry("Edit: Find Previous", "Shift+F3", "Edit", () => { FindPrevious(); return Task.CompletedTask; }),
            Entry("Edit: Find Next of Selection", "Ctrl+F3", "Edit", () => { FindNextOfSelection(); return Task.CompletedTask; }),
            Entry("Edit: Find Previous of Selection", "Ctrl+Shift+F3", "Edit", () => { FindPreviousOfSelection(); return Task.CompletedTask; }),
            Entry("Edit: Find in Selection", "Alt+L", "Edit", () => { FindInSelection(); return Task.CompletedTask; }),
            Entry("Edit: Replace…", "Ctrl+H", "Edit", () => { Replace(); return Task.CompletedTask; }),
            Entry("Edit: Find in Open Tabs…", "Ctrl+Shift+F", "Edit", () => FindInOpenTabs()),
            Entry("Edit: Invert Selection", null, "Edit", () => { InvertSelection(); return Task.CompletedTask; }),
            Entry("Edit: Search Web", null, "Edit", () => { SearchWeb(); return Task.CompletedTask; }),
            Entry("Edit: Go to Line…", "Ctrl+G", "Edit", () => GoToLine()),
            Entry("Edit: Go to Definition", "F12", "Edit", () => GoToDefinition()),
            Entry("Edit: Find References", "Shift+F12", "Edit", () => FindReferences()),
            Entry("Edit: Go to Symbol in Workspace…", "Ctrl+T", "Edit", () => GoToSymbolInWorkspace()),
            Entry("View: Document Outline…", "Ctrl+Shift+.", "View", () => ShowDocumentOutline()),
            Entry("Edit: Code Actions…", "Ctrl+.", "Edit", () => ShowCodeActions()),
            Entry("Edit: Rename Symbol…", "Ctrl+Shift+R", "Edit", () => RenameSymbol()),
            Entry("Edit: Toggle Line Comment", "Ctrl+/", "Edit", () => { ToggleLineComment(); return Task.CompletedTask; }),
            Entry("Edit: Insert Date/Time", "F5", "Edit", () => { InsertDateTime(); return Task.CompletedTask; }),
            Entry("Edit: Duplicate Line", "Shift+Alt+Down", "Edit", () => { DuplicateLine(); return Task.CompletedTask; }),
            Entry("Help: Check for Updates…", null, "Help", () => CheckForUpdates()),
            Entry("Help: About X-Pad", null, "Help", () => ShowAbout()),
            Entry("Edit: Upper Case", "Ctrl+U", "Edit", () => { UpperCase(); return Task.CompletedTask; }),
            Entry("Edit: Lower Case", "Ctrl+Shift+U", "Edit", () => { LowerCase(); return Task.CompletedTask; }),
            Entry("Edit: Title Case", null, "Edit", () => { TitleCase(); return Task.CompletedTask; }),
            Entry("Edit: Sort Lines A→Z", null, "Edit", () => { SortLinesAscending(); return Task.CompletedTask; }),
            Entry("Edit: Join Lines", "Ctrl+J", "Edit", () => { JoinLines(); return Task.CompletedTask; }),
            Entry("Edit: Remove Empty Lines", null, "Edit", () => { RemoveEmptyLines(); return Task.CompletedTask; }),
            Entry("Edit: Remove Duplicate Lines", null, "Edit", () => { RemoveDuplicateLines(); return Task.CompletedTask; }),
            Entry("Edit: Trim Trailing Whitespace", null, "Edit", () => { TrimTrailingWhitespace(); return Task.CompletedTask; }),
            Entry("Edit: Format Document", "Shift+Alt+F", "Edit", () => FormatDocument()),
            Entry("Edit: Add Next Occurrence", "Ctrl+Alt+Right", "Edit", () => { AddNextOccurrence(); return Task.CompletedTask; }),
            Entry("Edit: Select All Occurrences", "Ctrl+Shift+L", "Edit", () => { SelectAllOccurrences(); return Task.CompletedTask; }),
            Entry("Edit: Add Caret Above", "Ctrl+Alt+Up", "Edit", () => { AddCaretAbove(); return Task.CompletedTask; }),
            Entry("Edit: Add Caret Below", "Ctrl+Alt+Down", "Edit", () => { AddCaretBelow(); return Task.CompletedTask; }),
            Entry("Edit: Column Insert Carets", "Shift+Alt+Insert", "Edit", () => { ColumnInsertCarets(); return Task.CompletedTask; }),
            Entry("Edit: Select Current Line", "Ctrl+L", "Edit", () => { SelectCurrentLine(); return Task.CompletedTask; }),
            Entry("Edit: Expand Selection", "Shift+Alt+Right", "Edit", () => { ExpandSelection(); return Task.CompletedTask; }),
            Entry("Edit: Shrink Selection", "Shift+Alt+Left", "Edit", () => { ShrinkSelection(); return Task.CompletedTask; }),
            Entry("Edit: Trigger Completions", "Ctrl+Space", "Edit", () => { TriggerCompletions(); return Task.CompletedTask; }),
            Entry("Edit: Trigger AI Completion", "Ctrl+Alt+Space", "Edit", () => { TriggerAiCompletion(); return Task.CompletedTask; }),
            Entry("Edit: Jump to Matching Bracket", "Ctrl+M", "Edit", () => { JumpToMatchingBracket(); return Task.CompletedTask; }),

            Entry("View: Language Auto", null, "View", () => { SetLanguage(""); return Task.CompletedTask; }),
            Entry("View: Language C#", null, "View", () => { SetLanguage(".cs"); return Task.CompletedTask; }),
            Entry("View: Language Python", null, "View", () => { SetLanguage(".py"); return Task.CompletedTask; }),
            Entry("View: Language JavaScript", null, "View", () => { SetLanguage(".js"); return Task.CompletedTask; }),
            Entry("View: Language Markdown", null, "View", () => { SetLanguage(".md"); return Task.CompletedTask; }),
            Entry("View: Toggle Word Wrap", "Alt+Z", "View", () => { ToggleWordWrap(); return Task.CompletedTask; }),
            Entry("File: Toggle Read-only", null, "File", () => { ToggleReadOnly(); return Task.CompletedTask; }),
            Entry("View: Toggle Whitespace", null, "View", () => { ToggleWhitespace(); return Task.CompletedTask; }),
            Entry("View: Always on Top", null, "View", () => { ToggleAlwaysOnTop(); return Task.CompletedTask; }),
            Entry("View: Split Vertical", "Ctrl+Alt+V", "View", () => { ToggleSplitVertical(); return Task.CompletedTask; }),
            Entry("View: Split Horizontal", "Ctrl+Alt+H", "View", () => { ToggleSplitHorizontal(); return Task.CompletedTask; }),
            Entry("View: Close Split Editor", "Ctrl+Alt+W", "View", () => { CloseSplitEditor(); return Task.CompletedTask; }),
            Entry("View: Toggle Split Sync Scroll", "Ctrl+Alt+,", "View", () => { ToggleSplitSyncScroll(); return Task.CompletedTask; }),
            Entry("View: Toggle Split Sync Cursor", "Ctrl+Alt+.", "View", () => { ToggleSplitSyncCursor(); return Task.CompletedTask; }),
            Entry("View: Focus Primary Split Pane", "Ctrl+Alt+Left", "View", () => { FocusPrimarySplitPane(); return Task.CompletedTask; }),
            Entry("View: Focus Secondary Split Pane", "Ctrl+Alt+Right", "View", () => { FocusSecondarySplitPane(); return Task.CompletedTask; }),
            Entry("View: Toggle Terminal", "Ctrl+`", "View", () => { ToggleTerminal(); return Task.CompletedTask; }),
            Entry("View: Toggle AI Debug", null, "View", () => { ToggleAiDebug(); return Task.CompletedTask; }),
            Entry("View: Toggle Problems", "Ctrl+Shift+M", "View", () => { ToggleProblems(); return Task.CompletedTask; }),
            Entry("Edit: Trigger Signature Help", "Ctrl+Shift+Space", "Edit", () => { TriggerSignatureHelp(); return Task.CompletedTask; }),
            Entry("View: Toggle Bookmark", "Ctrl+F2", "View", () => { ToggleBookmark(); return Task.CompletedTask; }),
            Entry("View: Next Bookmark", "F2", "View", () => { NextBookmark(); return Task.CompletedTask; }),
            Entry("View: Previous Bookmark", "Shift+F2", "View", () => { PreviousBookmark(); return Task.CompletedTask; }),
            Entry("View: Clear Bookmarks", null, "View", () => { ClearBookmarks(); return Task.CompletedTask; }),
            Entry("View: Fold All", "Ctrl+K Ctrl+0", "View", () => { FoldAll(); return Task.CompletedTask; }),
            Entry("View: Unfold All", "Ctrl+K Ctrl+J", "View", () => { UnfoldAll(); return Task.CompletedTask; }),
            Entry("View: Move Tab Left", "Ctrl+Shift+PageUp", "View", () => { MoveTabLeft(); return Task.CompletedTask; }),
            Entry("View: Move Tab Right", "Ctrl+Shift+PageDown", "View", () => { MoveTabRight(); return Task.CompletedTask; }),
            Entry("View: Toggle Pin Tab", "Alt+P", "View", () => { TogglePinTab(SelectedTab); return Task.CompletedTask; }),
            Entry("View: Pin Tab", null, "View", () => { PinTab(SelectedTab); return Task.CompletedTask; }),
            Entry("View: Unpin Tab", null, "View", () => { UnpinTab(SelectedTab); return Task.CompletedTask; }),
            Entry("File: Clear Recent Files", null, "File", () => { ClearRecentFiles(); return Task.CompletedTask; }),
            Entry("File: Clear Favorites", null, "File", () => { ClearFavorites(); return Task.CompletedTask; }),
            Entry("File: Add to Favorites", null, "File", () => { AddFavorite(SelectedTab); return Task.CompletedTask; }),
            Entry("File: Remove from Favorites", null, "File", () => { RemoveFavorite(SelectedTab); return Task.CompletedTask; }),
            Entry("File: Save Named Session…", null, "File", () => SaveNamedSessionAs()),
            Entry("File: Delete Named Session…", null, "File", () => DeleteNamedSession()),
            Entry("View: Zoom In", "Ctrl+=", "View", () => { ZoomIn(); return Task.CompletedTask; }),
            Entry("View: Zoom Out", "Ctrl+-", "View", () => { ZoomOut(); return Task.CompletedTask; }),
            Entry("View: Zoom Reset", "Ctrl+0", "View", () => { ZoomReset(); return Task.CompletedTask; }),
            Entry("View: Dark Mode", null, "View", () => { ToggleDarkMode(); return Task.CompletedTask; }),
            Entry("View: Light Mode", null, "View", () => { ToggleLightMode(); return Task.CompletedTask; }),
            Entry("View: Monokai Theme", null, "View", () => { ToggleMonokaiTheme(); return Task.CompletedTask; }),
            Entry("View: Hacker Theme", null, "View", () => { ToggleHackerTheme(); return Task.CompletedTask; }),
            Entry("View: AMOLED Theme", null, "View", () => { ToggleAmoledTheme(); return Task.CompletedTask; }),
            Entry("View: GitHub Theme", null, "View", () => { ToggleGithubTheme(); return Task.CompletedTask; }),
            Entry("View: Import TextMate Theme…", null, "View", () => ImportTheme()),
            Entry("View: Toggle Explorer", "Ctrl+B", "View", () => { ToggleExplorer(); return Task.CompletedTask; }),
            Entry("View: Preferences…", "Ctrl+,", "View", () => OpenPreferences()),
            Entry("View: Command Palette…", "Ctrl+Shift+P", "View", () => OpenCommandPalette()),
            Entry("View: Quick Open…", "Ctrl+P", "View", () => OpenQuickOpen()),

            Entry("Tools: Install Send To", null, "Tools", () => { InstallSendTo(); return Task.CompletedTask; }),
            Entry("Tools: Register Open With (text types)", null, "Tools", () => { RegisterOpenWith(); return Task.CompletedTask; }),
        };

        foreach (var path in RecentFiles)
        {
            var capture = path;
            entries.Add(Entry(
                $"Open Recent: {Path.GetFileName(capture)}",
                null,
                "Recent",
                () => OpenFileFromPath(capture)));
        }

        foreach (var item in FavoriteMenuItems)
        {
            var capture = item.Path;
            entries.Add(Entry(
                $"Favorite: {item.Name}",
                null,
                "Favorites",
                () => OpenFileFromPath(capture)));
        }

        RefreshNamedSessions();
        foreach (var item in NamedSessionMenuItems)
        {
            var capture = item.Name;
            entries.Add(Entry(
                $"File: Open Session: {capture}",
                null,
                "Session",
                () => OpenNamedSession(capture)));
        }

        foreach (var theme in CustomThemes)
        {
            var id = theme.Id;
            var name = theme.Name;
            entries.Add(Entry(
                $"View: Theme {name}",
                null,
                "View",
                () => { ApplyCustomTheme(id); return Task.CompletedTask; }));
        }

        return entries;

        static PaletteEntry Entry(string label, string? shortcut, string group, Func<Task> invoke) =>
            new()
            {
                Label = label,
                Shortcut = shortcut,
                Group = group,
                InvokeAsync = invoke
            };
    }

    [RelayCommand]
    private void NewWindow()
    {
        var vm = new MainWindowViewModel(
            args: [],
            settings: _settingsService,
            restoreSession: false);
        var window = new MainWindow { DataContext = vm };
        window.Show();
        StatusText = "New window";
    }

    [RelayCommand]
    private void Exit()
    {
        GetHostWindow()?.Close();
    }

    [RelayCommand]
    private async Task OpenPreferences()
    {
        var owner = GetHostWindow();
        if (owner == null) return;

        var current = _settingsService.Current;
        var dialog = new PreferencesWindow(current, () => CheckForUpdatesAsync(interactive: true));
        var ok = await dialog.ShowDialog<bool>(owner);
        if (!ok || dialog.Result == null)
            return;

        _settingsService.Update(s =>
        {
            s.FontSize = dialog.Result.FontSize;
            s.FontFamily = dialog.Result.FontFamily;
            s.TabSize = dialog.Result.TabSize;
            s.InsertSpaces = dialog.Result.InsertSpaces;
            s.WordWrap = dialog.Result.WordWrap;
            s.WordCompletion = dialog.Result.WordCompletion;
            s.AutoCloseBrackets = dialog.Result.AutoCloseBrackets;
            s.MultiCursorEnabled = dialog.Result.MultiCursorEnabled;
            s.AutoIndent = dialog.Result.AutoIndent;
            s.IndentGuides = dialog.Result.IndentGuides;
            s.ShowWhitespace = dialog.Result.ShowWhitespace;
            s.TrimTrailingWhitespaceOnSave = dialog.Result.TrimTrailingWhitespaceOnSave;
            s.EnsureFinalNewlineOnSave = dialog.Result.EnsureFinalNewlineOnSave;
            s.BackupOnSave = dialog.Result.BackupOnSave;
            s.AutosaveIntervalSeconds = dialog.Result.AutosaveIntervalSeconds;
            s.MinimizeToTray = dialog.Result.MinimizeToTray;
            s.Theme = dialog.Result.Theme;
            s.FormatCommand = dialog.Result.FormatCommand;
            s.FormatOnSave = dialog.Result.FormatOnSave;
            s.FormatExtensions = dialog.Result.FormatExtensions;
            s.LanguageServers = dialog.Result.LanguageServers;
            s.AiCompletionEnabled = dialog.Result.AiCompletionEnabled;
            s.AiBaseUrl = dialog.Result.AiBaseUrl;
            s.AiApiKey = dialog.Result.AiApiKey;
            s.AiModel = dialog.Result.AiModel;
            s.AiAutomatic = dialog.Result.AiAutomatic;
            s.AiDebugMode = dialog.Result.AiDebugMode;
            s.CheckForUpdatesOnStartup = dialog.Result.CheckForUpdatesOnStartup;
            s.KeyBindings = dialog.Result.KeyBindings;
        });

        GetHostWindow()?.ApplyKeyBindings();

        _suppressViewStatus = true;
        // WordWrap preference is the default for new tabs; leave open tabs alone.
        WordWrap = dialog.Result.WordWrap;
        ShowWhitespace = dialog.Result.ShowWhitespace;
        _suppressViewStatus = false;
        if (!string.Equals(Theme, dialog.Result.Theme, StringComparison.OrdinalIgnoreCase))
            ApplyTheme(dialog.Result.Theme);
        else
            EditorThemeService.ApplyAppTheme(dialog.Result.Theme);

        RefreshCustomThemes();
        ConfigureAutosaveTimer();
        ApplyAiDebugModeFromSettings();

        foreach (var tab in Tabs)
        {
            tab.FontSize = dialog.Result.FontSize;
            tab.FontFamily = dialog.Result.FontFamily;
        }

        await _lspManager.ResetAsync();
        StatusText = "Preferences saved";
    }

    [RelayCommand]
    private Task CheckForUpdates() => CheckForUpdatesAsync(interactive: true);

    private async Task CheckForUpdatesAsync(bool interactive)
    {
        // MSIX / Store installs are updated by the Store; the package directory is immutable.
        if (PackageIdentity.IsPackaged())
        {
            if (interactive)
                StatusText = "This install is updated by the Microsoft Store.";
            return;
        }

        if (!interactive)
        {
            if (!ShouldRunStartupUpdateCheck())
                return;
        }

        MarkUpdateCheckAttempt();
        StatusText = "Checking for updates…";

        UpdateCheckResult result;
        try
        {
            result = await _updateService.CheckLatestAsync();
        }
        catch (Exception ex)
        {
            if (interactive)
                StatusText = $"Update check failed: {ex.Message}";
            return;
        }

        if (!result.Success)
        {
            if (interactive)
                StatusText = $"Update check failed: {result.Error}";
            return;
        }

        if (!result.UpdateAvailable)
        {
            if (interactive)
                StatusText = $"You're up to date (v{result.CurrentVersion}).";
            return;
        }

        var owner = GetHostWindow();
        if (owner == null)
        {
            StatusText = $"Update available: v{result.LatestVersion}";
            return;
        }

        var choice = await ShowUpdateAvailableDialogAsync(owner, result);
        if (choice == UpdatePromptChoice.Later)
        {
            StatusText = $"Update available: v{result.LatestVersion}";
            return;
        }

        if (choice == UpdatePromptChoice.OpenReleasePage)
        {
            OpenReleasePage(result.ReleaseUrl);
            StatusText = $"Opened release page for v{result.LatestVersion}";
            return;
        }

        if (!result.CanApplyInPlace)
        {
            OpenReleasePage(result.ReleaseUrl);
            StatusText = "This build can't update in place — opened the release page.";
            return;
        }

        if (!await ConfirmCloseAllForExitAsync())
        {
            StatusText = "Update cancelled";
            return;
        }

        try
        {
            StatusText = $"Downloading v{result.LatestVersion}…";
            await _updateService.ApplyUpdateAsync(result);
            SaveSession(immediate: true);
            StatusText = "Installing update…";
            // Bypass the window Closing prompt; the helper waits for this PID.
            Environment.Exit(0);
        }
        catch (Exception ex)
        {
            StatusText = $"Update failed: {ex.Message}";
        }
    }

    private bool ShouldRunStartupUpdateCheck()
    {
        var raw = _settingsService.Current.LastUpdateCheckUtc;
        if (string.IsNullOrWhiteSpace(raw))
            return true;
        if (!DateTime.TryParse(raw, null, System.Globalization.DateTimeStyles.RoundtripKind, out var last))
            return true;
        return DateTime.UtcNow - last.ToUniversalTime() >= TimeSpan.FromHours(12);
    }

    private void MarkUpdateCheckAttempt()
    {
        _settingsService.Update(s =>
            s.LastUpdateCheckUtc = DateTime.UtcNow.ToString("o"));
    }

    private enum UpdatePromptChoice
    {
        Later,
        UpdateNow,
        OpenReleasePage
    }

    private static async Task<UpdatePromptChoice> ShowUpdateAvailableDialogAsync(Window owner, UpdateCheckResult result)
    {
        var dialog = new Window
        {
            Title = "Update available",
            Width = 520,
            Height = 360,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = true,
            MinWidth = 420,
            MinHeight = 280
        };

        var choice = UpdatePromptChoice.Later;
        var notes = new TextBox
        {
            Text = string.IsNullOrWhiteSpace(result.ReleaseNotes)
                ? "(No release notes)"
                : result.ReleaseNotes,
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            MinHeight = 140
        };

        var later = new Button { Content = "Later", Width = 100 };
        var openPage = new Button { Content = "Open release page", Width = 140 };
        var update = new Button
        {
            Content = result.CanApplyInPlace ? "Update now" : "Download…",
            Width = 110,
            IsDefault = true
        };

        later.Click += (_, _) =>
        {
            choice = UpdatePromptChoice.Later;
            dialog.Close();
        };
        openPage.Click += (_, _) =>
        {
            choice = UpdatePromptChoice.OpenReleasePage;
            dialog.Close();
        };
        update.Click += (_, _) =>
        {
            choice = result.CanApplyInPlace
                ? UpdatePromptChoice.UpdateNow
                : UpdatePromptChoice.OpenReleasePage;
            dialog.Close();
        };

        var buttons = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Children = { later, openPage, update }
        };
        DockPanel.SetDock(buttons, Avalonia.Controls.Dock.Bottom);

        dialog.Content = new DockPanel
        {
            Margin = new Thickness(16),
            Children =
            {
                buttons,
                new StackPanel
                {
                    Spacing = 10,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = $"X-Pad {result.LatestVersion} is available (you have {result.CurrentVersion}).",
                            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                            FontWeight = Avalonia.Media.FontWeight.SemiBold
                        },
                        new TextBlock { Text = "Release notes", Opacity = 0.75 },
                        notes
                    }
                }
            }
        };

        await dialog.ShowDialog(owner);
        return choice;
    }

    private static void OpenReleasePage(string? url)
    {
        var target = string.IsNullOrWhiteSpace(url)
            ? $"https://github.com/{UpdateService.Owner}/{UpdateService.Repo}/releases/latest"
            : url;
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch
        {
            // Ignore browser launch failures.
        }
    }

    private void RememberRecent(string path)
    {
        _settingsService.Update(s =>
        {
            s.RecentFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
            s.RecentFiles.Insert(0, path);
            var max = Math.Max(1, s.MaxRecentFiles);
            if (s.RecentFiles.Count > max)
                s.RecentFiles.RemoveRange(max, s.RecentFiles.Count - max);
        });
        RefreshRecentFiles();
    }

    private void RemoveRecent(string path)
    {
        _settingsService.Update(s =>
            s.RecentFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase)));
        RefreshRecentFiles();
    }

    private void RefreshRecentFiles()
    {
        RecentFiles.Clear();
        foreach (var path in _settingsService.Current.RecentFiles)
            RecentFiles.Add(path);
        RecentFilesChanged?.Invoke(this, EventArgs.Empty);
    }
}
