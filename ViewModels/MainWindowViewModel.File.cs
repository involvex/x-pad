using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using x_pad.Models;
using x_pad.Services;
using x_pad.Views;

namespace x_pad.ViewModels;

public partial class MainWindowViewModel
{

    private void ConfigureAutosaveTimer()
    {
        var seconds = Math.Max(0, _settingsService.Current.AutosaveIntervalSeconds);
        _autosaveTimer.Stop();
        if (seconds <= 0)
            return;

        _autosaveTimer.Interval = TimeSpan.FromSeconds(seconds);
        _autosaveTimer.Start();
    }

    private async Task AutosaveTickAsync()
    {
        if (_autosaveRunning)
            return;

        var dirty = Tabs.Where(t => t.IsDirty && !string.IsNullOrWhiteSpace(t.FilePath)).ToList();
        if (dirty.Count == 0)
            return;

        _autosaveRunning = true;
        try
        {
            var saved = 0;
            foreach (var tab in dirty)
            {
                if (await SaveTabAsync(tab))
                    saved++;
            }

            if (saved > 0)
                StatusText = $"Autosaved {saved} file(s)";
        }
        finally
        {
            _autosaveRunning = false;
        }
    }

    private void OpenFileSync(string path)
    {
        var existing = Tabs.FirstOrDefault(t =>
            t.FilePath != null &&
            string.Equals(t.FilePath, path, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
        {
            SelectedTab = existing;
            return;
        }

        var tab = new DocumentViewModel
        {
            WordWrap = WordWrap,
            FontSize = _settingsService.Current.FontSize,
            FontFamily = _settingsService.Current.FontFamily
        };

        var preferSpaces = _settingsService.Current.InsertSpaces;
        if (File.Exists(path))
        {
            var snapshot = _fileService.ReadFile(path);
            tab.ApplySnapshot(snapshot, path, preferSpaces);
            RememberRecent(path);
            if (snapshot.IsLargeFile)
                StatusText = LargeFilePolicy.StatusMessage(snapshot.SourceBytes?.LongLength ?? 0);
        }
        else
        {
            tab.SetNewFile(path, preferSpaces);
        }

        Tabs.Add(tab);
        SelectedTab = tab;
        SyncFileWatchers();
    }

    [RelayCommand]
    private void NewTab()
    {
        _untitledCount++;
        var tab = new DocumentViewModel
        {
            WordWrap = WordWrap,
            FontSize = _settingsService.Current.FontSize,
            FontFamily = _settingsService.Current.FontFamily
        };
        tab.SetUntitled($"Untitled {_untitledCount}", _settingsService.Current.InsertSpaces);
        Tabs.Add(tab);
        SelectedTab = tab;
        StatusText = "New document";
        EnsureDocumentsBound();
    }

    [RelayCommand]
    private async Task OpenFile()
    {
        var topLevel = GetHostWindow();
        if (topLevel == null) return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open File",
            AllowMultiple = true
        });

        foreach (var file in files)
            await OpenFileFromPath(file.Path.LocalPath);
    }

    public async Task OpenFileFromPath(
        string path,
        int? restoreLine = null,
        int? restoreColumn = null,
        string? languageOverrideExtension = null)
    {
        if (string.IsNullOrWhiteSpace(path)) return;

        try
        {
            path = Path.GetFullPath(path);
        }
        catch
        {
            return;
        }

        var existing = Tabs.FirstOrDefault(t =>
            t.FilePath != null &&
            string.Equals(t.FilePath, path, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
        {
            SelectedTab = existing;
            if (languageOverrideExtension != null)
                existing.LanguageOverrideExtension = languageOverrideExtension;
            if (restoreLine is int line)
            {
                existing.PendingRestoreLine = line;
                existing.PendingRestoreColumn = restoreColumn ?? 1;
                GetSelectedEditor()?.RestorePendingCaret();
            }
            GetSelectedEditor()?.RefreshGrammar();
            StatusText = $"Already open: {Path.GetFileName(path)}";
            return;
        }

        try
        {
            var tab = new DocumentViewModel
            {
                WordWrap = WordWrap,
                FontSize = _settingsService.Current.FontSize,
                FontFamily = _settingsService.Current.FontFamily,
                LanguageOverrideExtension = languageOverrideExtension,
                PendingRestoreLine = restoreLine,
                PendingRestoreColumn = restoreColumn
            };

            var preferSpaces = _settingsService.Current.InsertSpaces;
            if (File.Exists(path))
            {
                var snapshot = await _fileService.ReadFileAsync(path);
                tab.ApplySnapshot(snapshot, path, preferSpaces);
                RememberRecent(path);
                StatusText = snapshot.IsLargeFile
                    ? LargeFilePolicy.StatusMessage(snapshot.SourceBytes?.LongLength ?? 0)
                    : $"Opened {Path.GetFileName(path)}";
            }
            else
            {
                tab.SetNewFile(path, preferSpaces);
                StatusText = $"New file: {Path.GetFileName(path)}";
            }

            Tabs.Add(tab);
            SelectedTab = tab;

            // Drop the initial empty untitled tab if it was the only placeholder
            var emptyUntitled = Tabs.FirstOrDefault(t =>
                t != tab && t.FilePath == null && !t.IsDirty && string.IsNullOrEmpty(t.Text));
            if (emptyUntitled != null && Tabs.Count > 1)
                Tabs.Remove(emptyUntitled);

            SaveSession();
            SyncFileWatchers();
        }
        catch (Exception ex)
        {
            StatusText = $"Open failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task SaveFile()
    {
        if (SelectedTab == null) return;
        await SaveTabAsync(SelectedTab);
    }

    [RelayCommand]
    private async Task SaveFileAs()
    {
        if (SelectedTab == null) return;
        await SaveTabAsAsync(SelectedTab);
    }

    private async Task<bool> SaveTabAsync(DocumentViewModel tab, bool runFormatOnSave = true)
    {
        if (string.IsNullOrWhiteSpace(tab.FilePath))
            return await SaveTabAsAsync(tab, runFormatOnSave);

        if (tab.IsReadOnly)
        {
            StatusText = "File is read-only — use Save As or clear Read-only";
            return false;
        }

        try
        {
            if (runFormatOnSave)
                await TryLspFormatBeforeSaveAsync(tab);

            ApplySaveCleanup(tab);
            _fileWatcher.IgnoreOwnWrite(tab.FilePath);
            await _fileService.WriteFileAsync(
                tab.FilePath,
                tab.Text,
                tab.TextEncoding,
                tab.HasBom,
                tab.LineEndingKind,
                backupExisting: _settingsService.Current.BackupOnSave);
            tab.MarkClean(tab.FilePath);
            RefreshSourceBytesAfterSave(tab);
            RememberRecent(tab.FilePath);
            SaveSession();
            PersistRecoverySnapshots();
            StatusText = $"Saved {Path.GetFileName(tab.FilePath)}";
            if (runFormatOnSave)
                await TryFormatTabAsync(tab, onlyIfFormatOnSave: true);
            return true;
        }
        catch (Exception ex)
        {
            StatusText = $"Save failed: {ex.Message}";
            return false;
        }
    }

    private void RefreshSourceBytesAfterSave(DocumentViewModel tab)
    {
        if (string.IsNullOrWhiteSpace(tab.FilePath))
            return;

        try
        {
            tab.SourceBytes = FileService.Encode(tab.Text, tab.TextEncoding, tab.HasBom);
            var info = new FileInfo(tab.FilePath);
            tab.IsReadOnly = (info.Attributes & FileAttributes.ReadOnly) != 0;
            tab.IsLargeFile = LargeFilePolicy.IsLarge(tab.SourceBytes.LongLength);
        }
        catch
        {
            // Ignore attribute refresh failures
        }
    }

    private void ApplySaveCleanup(DocumentViewModel tab)
    {
        var settings = _settingsService.Current;
        if (!settings.TrimTrailingWhitespaceOnSave && !settings.EnsureFinalNewlineOnSave)
            return;

        // Prefer the live editor so undo stack stays coherent with the visible buffer.
        var editor = GetHostWindow()?.FindDocumentEditor(tab) ??
                     (ReferenceEquals(tab, SelectedTab) ? GetSelectedEditor() : null);
        if (editor != null)
        {
            if (settings.TrimTrailingWhitespaceOnSave)
                editor.TrimTrailingWhitespace();
            if (settings.EnsureFinalNewlineOnSave)
                editor.EnsureFinalNewline();
            return;
        }

        if (settings.TrimTrailingWhitespaceOnSave)
        {
            var lines = tab.Text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (var i = 0; i < lines.Length; i++)
                lines[i] = lines[i].TrimEnd(' ', '\t');
            var joined = string.Join(tab.LineEndingKind.ToNewLine(), lines);
            if (!string.Equals(tab.Text, joined, StringComparison.Ordinal))
                tab.Document.Text = joined;
        }

        if (settings.EnsureFinalNewlineOnSave && tab.Text.Length > 0)
        {
            var last = tab.Text[^1];
            if (last is not ('\n' or '\r'))
                tab.Document.Insert(tab.Document.TextLength, tab.LineEndingKind.ToNewLine());
        }
    }

    private async Task<bool> SaveTabAsAsync(DocumentViewModel tab, bool runFormatOnSave = true)
    {
        var topLevel = GetHostWindow();
        if (topLevel == null) return false;

        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save File As",
            SuggestedFileName = tab.FilePath != null
                ? Path.GetFileName(tab.FilePath)
                : "Untitled.txt"
        });

        if (file == null)
            return false;

        var path = file.Path.LocalPath;
        try
        {
            // LSP format-on-save runs only for in-place Save (same path). Save As keeps the
            // external FormatCommand post-save path when configured.
            ApplySaveCleanup(tab);
            _fileWatcher.IgnoreOwnWrite(path);
            await _fileService.WriteFileAsync(
                path,
                tab.Text,
                tab.TextEncoding,
                tab.HasBom,
                tab.LineEndingKind,
                backupExisting: _settingsService.Current.BackupOnSave && File.Exists(path));
            tab.IsReadOnly = false;
            tab.MarkClean(path);
            RefreshSourceBytesAfterSave(tab);
            RememberRecent(path);
            SaveSession();
            SyncFileWatchers();
            PersistRecoverySnapshots();
            StatusText = $"Saved {Path.GetFileName(path)}";
            if (runFormatOnSave)
                await TryFormatTabAsync(tab, onlyIfFormatOnSave: true);
            return true;
        }
        catch (Exception ex)
        {
            StatusText = $"Save failed: {ex.Message}";
            return false;
        }
    }

    /// <summary>
    /// Format-on-save via LSP before the disk write so the saved bytes match the buffer
    /// (external <see cref="FormatCommand"/> still runs after save).
    /// </summary>
    private async Task TryLspFormatBeforeSaveAsync(DocumentViewModel tab)
    {
        var settings = _settingsService.Current;
        if (!settings.FormatOnSave)
            return;
        if (!string.IsNullOrWhiteSpace(settings.FormatCommand))
            return;

        await TryLspFormatTabAsync(tab, interactive: false);
    }

    private async Task TryFormatTabAsync(DocumentViewModel tab, bool onlyIfFormatOnSave)
    {
        var settings = _settingsService.Current;
        if (string.IsNullOrWhiteSpace(settings.FormatCommand))
            return;
        if (onlyIfFormatOnSave && !settings.FormatOnSave)
            return;
        if (string.IsNullOrWhiteSpace(tab.FilePath) || !File.Exists(tab.FilePath))
            return;
        if (!FormatCommandHelper.MatchesExtension(tab.FilePath, settings.FormatExtensions))
            return;

        var line = Math.Max(1, tab.LineNumber);
        var column = Math.Max(1, tab.ColumnNumber);
        StatusText = $"Formatting {Path.GetFileName(tab.FilePath)}…";

        var result = await _formatService.FormatFileAsync(settings.FormatCommand, tab.FilePath);
        if (!result.Success)
        {
            StatusText = $"Format failed: {result.Error}";
            return;
        }

        try
        {
            var snapshot = await _fileService.ReadFileAsync(tab.FilePath);
            tab.PendingRestoreLine = line;
            tab.PendingRestoreColumn = column;
            tab.ApplySnapshot(snapshot, tab.FilePath, settings.InsertSpaces);
            var editor = GetHostWindow()?.FindDocumentEditor(tab) ??
                         (ReferenceEquals(tab, SelectedTab) ? GetSelectedEditor() : null);
            editor?.RefreshEditorOptions();
            editor?.RestorePendingCaret();
            StatusText = $"Formatted {Path.GetFileName(tab.FilePath)}";
        }
        catch (Exception ex)
        {
            StatusText = $"Format reload failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task SaveAll()
    {
        foreach (var tab in Tabs.ToList())
        {
            if (!tab.IsDirty && tab.FilePath != null)
                continue;
            var ok = await SaveTabAsync(tab);
            if (!ok && string.IsNullOrWhiteSpace(tab.FilePath))
                break;
        }
        StatusText = "All files saved";
    }

    [RelayCommand]
    private async Task CloseTab(object? parameter)
    {
        // Tab × buttons pass DocumentViewModel; menu/keybinding may pass null or wrong DC.
        var tab = parameter as DocumentViewModel ?? SelectedTab;
        if (tab == null) return;

        await CloseTabCoreAsync(tab);
    }

    private async Task CloseTabCoreAsync(DocumentViewModel tab)
    {
        if (!await ConfirmCloseAsync(tab))
            return;

        RememberClosedTab(tab);
        var index = Tabs.IndexOf(tab);
        Tabs.Remove(tab);

        if (Tabs.Count == 0)
            NewTab();
        else if (SelectedTab == null || !Tabs.Contains(SelectedTab))
            SelectedTab = Tabs[Math.Max(0, Math.Min(index, Tabs.Count - 1))];

        SaveSession();
    }

    [RelayCommand]
    private async Task CloseAll()
    {
        foreach (var tab in Tabs.Where(t => !t.IsPinned).ToList())
        {
            if (!await ConfirmCloseAsync(tab))
                return;
            RememberClosedTab(tab);
            Tabs.Remove(tab);
        }
        if (Tabs.Count == 0)
            NewTab();
        SaveSession();
    }

    [RelayCommand]
    private async Task CloseOthers()
    {
        if (SelectedTab == null) return;
        var keep = SelectedTab;
        foreach (var tab in Tabs.Where(t => t != keep && !t.IsPinned).ToList())
        {
            if (!await ConfirmCloseAsync(tab))
                return;
            RememberClosedTab(tab);
            Tabs.Remove(tab);
        }
        SaveSession();
    }

    [RelayCommand]
    private async Task ReopenClosedTab()
    {
        if (_closedTabs.Count == 0)
        {
            StatusText = "No closed tab to reopen";
            return;
        }

        var snap = _closedTabs[^1];
        _closedTabs.RemoveAt(_closedTabs.Count - 1);

        if (!string.IsNullOrWhiteSpace(snap.FilePath) &&
            snap.Text == null &&
            File.Exists(snap.FilePath))
        {
            await OpenFileFromPath(
                snap.FilePath,
                snap.Line,
                snap.Column,
                snap.LanguageOverrideExtension);
            if (snap.IsPinned)
            {
                var reopened = Tabs.FirstOrDefault(t =>
                    t.FilePath != null &&
                    string.Equals(t.FilePath, snap.FilePath, StringComparison.OrdinalIgnoreCase));
                if (reopened != null && !reopened.IsPinned)
                    PinTab(reopened);
            }

            if (snap.IsSplit)
            {
                var reopenedSplit = Tabs.FirstOrDefault(t =>
                    t.FilePath != null &&
                    string.Equals(t.FilePath, snap.FilePath, StringComparison.OrdinalIgnoreCase));
                if (reopenedSplit != null)
                {
                    reopenedSplit.Split.SyncScroll = snap.SyncScroll;
                    reopenedSplit.Split.SyncCursor = snap.SyncCursor;
                    reopenedSplit.Split.SplitVertical = snap.SplitVertical;
                    reopenedSplit.Split.IsSplit = true;
                }
            }
            StatusText = $"Reopened {Path.GetFileName(snap.FilePath)}";
            return;
        }

        if (string.IsNullOrWhiteSpace(snap.FilePath) &&
            string.IsNullOrEmpty(snap.Text) &&
            !snap.WasDirty)
        {
            NewTab();
            StatusText = "Reopened empty tab";
            return;
        }

        var tab = new DocumentViewModel
        {
            WordWrap = WordWrap,
            FontSize = _settingsService.Current.FontSize,
            FontFamily = _settingsService.Current.FontFamily,
            LanguageOverrideExtension = snap.LanguageOverrideExtension,
            PendingRestoreLine = snap.Line,
            PendingRestoreColumn = snap.Column
        };

        var title = snap.Title;
        if (string.IsNullOrWhiteSpace(snap.FilePath) &&
            title.StartsWith("Untitled", StringComparison.Ordinal))
        {
            _untitledCount++;
            title = $"Untitled {_untitledCount}";
        }

        tab.RestoreClosedBuffer(
            snap.FilePath,
            title,
            snap.Text ?? "",
            snap.WasDirty,
            snap.LineEndingKind,
            snap.TextEncoding ?? FileService.CreateUtf8(false),
            snap.HasBom,
            snap.EncodingName,
            snap.InsertSpaces);
        tab.IsPinned = snap.IsPinned;
        tab.Split.SyncScroll = snap.SyncScroll;
        tab.Split.SyncCursor = snap.SyncCursor;
        tab.Split.SplitVertical = snap.SplitVertical;
        tab.Split.IsSplit = snap.IsSplit;

        InsertTabOrdered(tab);
        SelectedTab = tab;
        GetSelectedEditor()?.RefreshGrammar();
        StatusText = $"Reopened {tab.BaseTitle}";
        SaveSession();
    }

    private void RememberClosedTab(DocumentViewModel tab)
    {
        var hasPath = !string.IsNullOrWhiteSpace(tab.FilePath);
        var reloadFromDisk = hasPath && !tab.IsDirty && File.Exists(tab.FilePath);

        _closedTabs.Add(new ClosedTabSnapshot
        {
            FilePath = tab.FilePath,
            Title = tab.BaseTitle,
            Text = reloadFromDisk ? null : tab.Text,
            WasDirty = tab.IsDirty,
            LanguageOverrideExtension = tab.LanguageOverrideExtension,
            LineEndingKind = tab.LineEndingKind,
            EncodingName = tab.Encoding,
            HasBom = tab.HasBom,
            TextEncoding = tab.TextEncoding,
            InsertSpaces = tab.InsertSpaces,
            Line = Math.Max(1, tab.LineNumber),
            Column = Math.Max(1, tab.ColumnNumber),
            IsPinned = tab.IsPinned,
            IsSplit = tab.IsSplit,
            SplitVertical = tab.SplitVertical,
            SyncScroll = tab.Split.SyncScroll,
            SyncCursor = tab.Split.SyncCursor
        });

        while (_closedTabs.Count > MaxClosedTabs)
            _closedTabs.RemoveAt(0);
    }

    public async Task<bool> ConfirmCloseAllForExitAsync()
    {
        foreach (var tab in Tabs.ToList())
        {
            if (!await ConfirmCloseAsync(tab))
                return false;
        }

        // Only the last window writes session + clears crash recovery so New Window
        // closings do not wipe the primary session mid-flight.
        if (IsLastMainWindow())
        {
            SaveSession(immediate: true);
            _recoveryService.MarkCleanExit();
        }

        _fileWatcher.Dispose();
        EditorThemeService.Store.Changed -= OnCustomThemeLibraryChanged;
        return true;
    }

    private async Task<bool> ConfirmCloseAsync(DocumentViewModel tab)
    {
        if (!tab.IsDirty)
            return true;

        var owner = GetHostWindow();
        if (owner == null)
            return true;

        var dialog = new ConfirmSaveWindow(tab.Title);
        var result = await dialog.ShowDialog<ConfirmSaveResult>(owner);
        return result switch
        {
            ConfirmSaveResult.Discard => true,
            ConfirmSaveResult.Save => await SaveTabAsync(tab),
            _ => false
        };
    }

    [RelayCommand]
    private async Task CopyFullPath(object? parameter)
    {
        var path = ResolveTabPath(parameter);
        if (string.IsNullOrWhiteSpace(path))
        {
            StatusText = "No file path";
            return;
        }

        var top = GetHostWindow();
        if (top?.Clipboard == null)
        {
            StatusText = "Clipboard unavailable";
            return;
        }

        await top.Clipboard.SetTextAsync(path);
        StatusText = "Path copied";
    }

    [RelayCommand]
    private void RevealInExplorer(object? parameter)
    {
        var path = ResolveTabPath(parameter);
        if (string.IsNullOrWhiteSpace(path))
        {
            StatusText = "No file path";
            return;
        }

        try
        {
            if (OperatingSystem.IsWindows())
            {
                if (File.Exists(path))
                    System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{path}\"");
                else
                {
                    var dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                        System.Diagnostics.Process.Start("explorer.exe", dir);
                    else
                    {
                        StatusText = "Path not found";
                        return;
                    }
                }
            }
            else if (OperatingSystem.IsMacOS())
            {
                System.Diagnostics.Process.Start("open", ["-R", path]);
            }
            else
            {
                var dir = File.Exists(path) ? Path.GetDirectoryName(path) : path;
                if (!string.IsNullOrEmpty(dir))
                    System.Diagnostics.Process.Start("xdg-open", dir);
            }

            StatusText = "Revealed in file manager";
        }
        catch (Exception ex)
        {
            StatusText = $"Reveal failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void InstallSendTo()
    {
        if (!OperatingSystem.IsWindows())
        {
            StatusText = "SendTo install is Windows-only";
            return;
        }

        try
        {
            var path = new WindowsIntegrationService().InstallSendToShortcut();
            StatusText = $"SendTo shortcut created: {path}";
        }
        catch (Exception ex)
        {
            StatusText = $"SendTo install failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void RegisterOpenWith()
    {
        if (!OperatingSystem.IsWindows())
        {
            StatusText = "Open With registration is Windows-only";
            return;
        }

        try
        {
            var count = new WindowsIntegrationService().RegisterOpenWith();
            StatusText = $"Registered X-Pad in Open With for {count} extension(s) (per-user)";
        }
        catch (Exception ex)
        {
            StatusText = $"Open With registration failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task ReloadFromDisk()
    {
        var tab = SelectedTab;
        if (tab?.FilePath == null)
        {
            StatusText = "No file on disk";
            return;
        }

        if (!File.Exists(tab.FilePath))
        {
            StatusText = $"Missing: {tab.FilePath}";
            return;
        }

        if (tab.IsDirty)
        {
            var owner = GetHostWindow();
            if (owner == null)
                return;

            var prompt = new Window
            {
                Title = "Reload from Disk",
                Width = 420,
                Height = 160,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                CanResize = false
            };
            var reload = new Button { Content = "Reload", Width = 90, IsDefault = true };
            var cancel = new Button { Content = "Cancel", Width = 90, IsCancel = true };
            var tcs = new TaskCompletionSource<bool>();
            reload.Click += (_, _) => { tcs.TrySetResult(true); prompt.Close(); };
            cancel.Click += (_, _) => { tcs.TrySetResult(false); prompt.Close(); };
            prompt.Closed += (_, _) => tcs.TrySetResult(false);
            prompt.Content = new StackPanel
            {
                Margin = new Thickness(16),
                Spacing = 12,
                Children =
                {
                    new TextBlock
                    {
                        Text = $"Reload \"{Path.GetFileName(tab.FilePath)}\" and discard unsaved changes?",
                        TextWrapping = Avalonia.Media.TextWrapping.Wrap
                    },
                    new StackPanel
                    {
                        Orientation = Avalonia.Layout.Orientation.Horizontal,
                        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
                        Spacing = 8,
                        Children = { cancel, reload }
                    }
                }
            };
            _ = prompt.ShowDialog(owner);
            if (!await tcs.Task)
                return;
        }

        try
        {
            var snapshot = await _fileService.ReadFileAsync(tab.FilePath);
            tab.ApplySnapshot(snapshot, tab.FilePath, _settingsService.Current.InsertSpaces);
            GetSelectedEditor()?.RefreshEditorOptions();
            StatusText = $"Reloaded {Path.GetFileName(tab.FilePath)}";
        }
        catch (Exception ex)
        {
            StatusText = $"Reload failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void OpenWithVsCode(object? parameter)
    {
        var path = ResolveTabPath(parameter);
        if (ExternalAppLauncher.TryOpen(ExternalAppKind.VsCode, path, out var error))
            StatusText = "Opened in VS Code";
        else
            StatusText = error;
    }

    [RelayCommand]
    private void OpenWithCursor(object? parameter)
    {
        var path = ResolveTabPath(parameter);
        if (ExternalAppLauncher.TryOpen(ExternalAppKind.Cursor, path, out var error))
            StatusText = "Opened in Cursor";
        else
            StatusText = error;
    }

    [RelayCommand]
    private void OpenWithWindowsTerminal(object? parameter)
    {
        var path = ResolveTabPath(parameter);
        if (ExternalAppLauncher.TryOpen(ExternalAppKind.WindowsTerminal, path, out var error))
            StatusText = string.IsNullOrEmpty(error) ? "Opened Windows Terminal" : error;
        else
            StatusText = error;
    }

    private string? ResolveTabPath(object? parameter)
    {
        if (parameter is DocumentViewModel tab)
            return tab.FilePath ?? SelectedTab?.FilePath;
        return SelectedTab?.FilePath;
    }

    [RelayCommand]
    private async Task ExportPdf()
    {
        if (SelectedTab == null)
            return;

        var owner = GetHostWindow();
        if (owner == null)
            return;

        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export as PDF",
            SuggestedFileName = Path.GetFileNameWithoutExtension(SelectedTab.BaseTitle) + ".pdf",
            FileTypeChoices =
            [
                new FilePickerFileType("PDF") { Patterns = ["*.pdf"] }
            ]
        });
        if (file == null)
            return;

        var path = file.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path))
        {
            StatusText = "Could not resolve PDF path";
            return;
        }

        try
        {
            var text = GetSelectedEditor()?.GetExportText() ?? SelectedTab.Text;
            PdfExportService.ExportPlainText(
                path,
                SelectedTab.BaseTitle,
                text,
                "Consolas",
                (float)Math.Clamp(SelectedTab.FontSize, 8, 14));
            StatusText = $"Exported PDF: {Path.GetFileName(path)}";
        }
        catch (Exception ex)
        {
            StatusText = $"PDF export failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void CycleLineEnding()
    {
        if (SelectedTab == null) return;
        var next = SelectedTab.LineEndingKind switch
        {
            LineEndingKind.Lf => LineEndingKind.Crlf,
            LineEndingKind.Crlf => LineEndingKind.Cr,
            _ => LineEndingKind.Lf
        };
        SelectedTab.SetLineEnding(next);
        MarkDirtyForMetaChange(SelectedTab);
        StatusText = $"Line ending: {next.ToDisplay()}";
    }

    [RelayCommand]
    private void CycleIndentStyle()
    {
        if (SelectedTab == null) return;
        SelectedTab.SetInsertSpaces(!SelectedTab.InsertSpaces);
        GetSelectedEditor()?.RefreshEditorOptions();
        StatusText = $"Indent: {SelectedTab.IndentStyle}";
    }

    [RelayCommand]
    private void SetLanguage(object? parameter)
    {
        if (SelectedTab == null)
            return;

        var extensionOrAuto = parameter as string;
        SelectedTab.LanguageOverrideExtension =
            string.IsNullOrWhiteSpace(extensionOrAuto) ? null : extensionOrAuto;

        GetSelectedEditor()?.RefreshGrammar();
        StatusText = SelectedTab.LanguageOverrideExtension == null
            ? $"Language: {SelectedTab.Language} (auto)"
            : $"Language: {SelectedTab.Language}";
    }

    [RelayCommand]
    private async Task CycleEncoding()
    {
        if (SelectedTab == null) return;
        if (!SelectedTab.HasBom && SelectedTab.Encoding.StartsWith("UTF-8", StringComparison.OrdinalIgnoreCase))
            await SetEncodingUtf8Bom();
        else if (SelectedTab.Encoding.Contains("UTF-8", StringComparison.OrdinalIgnoreCase))
            await SetEncodingUtf16Le();
        else if (SelectedTab.Encoding.Contains("UTF-16 LE", StringComparison.OrdinalIgnoreCase))
            await SetEncodingUtf16Be();
        else if (SelectedTab.Encoding.Contains("UTF-16", StringComparison.OrdinalIgnoreCase))
            await SetEncodingLatin1();
        else
            await SetEncodingUtf8();
    }

    [RelayCommand]
    private Task SetEncodingUtf8() =>
        ApplyEncodingAsync(FileService.CreateUtf8(false), hasBom: false, "UTF-8");

    [RelayCommand]
    private Task SetEncodingUtf8Bom() =>
        ApplyEncodingAsync(FileService.CreateUtf8(false), hasBom: true, "UTF-8 BOM");

    [RelayCommand]
    private Task SetEncodingUtf16Le() =>
        ApplyEncodingAsync(new UnicodeEncoding(bigEndian: false, byteOrderMark: true), hasBom: true, "UTF-16 LE");

    [RelayCommand]
    private Task SetEncodingUtf16Be() =>
        ApplyEncodingAsync(new UnicodeEncoding(bigEndian: true, byteOrderMark: true), hasBom: true, "UTF-16 BE");

    [RelayCommand]
    private Task SetEncodingLatin1() =>
        ApplyEncodingAsync(Encoding.Latin1, hasBom: false, "LATIN1");

    private async Task ApplyEncodingAsync(Encoding encoding, bool hasBom, string displayName)
    {
        if (SelectedTab == null)
            return;

        var tab = SelectedTab;
        var canRedeode = tab.SourceBytes is { Length: > 0 } ||
                         (!string.IsNullOrWhiteSpace(tab.FilePath) && File.Exists(tab.FilePath));

        if (canRedeode)
        {
            if (tab.IsDirty)
            {
                var owner = GetHostWindow();
                if (owner == null)
                    return;

                if (!await ConfirmEncodingReloadAsync(owner, tab, displayName))
                    return;
            }

            try
            {
                var bytes = tab.SourceBytes;
                if (bytes == null || bytes.Length == 0)
                    bytes = await File.ReadAllBytesAsync(tab.FilePath!);

                var (decodedEncoding, decodedBom, text) = FileService.DecodeWith(bytes, encoding, hasBom);
                tab.SourceBytes = bytes;
                tab.ApplyDecodedText(text, decodedEncoding, decodedBom, displayName);
                GetSelectedEditor()?.RefreshGrammar();
                GetSelectedEditor()?.RefreshEditorOptions();
                StatusText = $"Re-decoded as {displayName}";
                return;
            }
            catch (Exception ex)
            {
                StatusText = $"Re-decode failed: {ex.Message}";
                return;
            }
        }

        tab.TextEncoding = encoding;
        tab.HasBom = hasBom;
        tab.Encoding = displayName;
        MarkDirtyForMetaChange(tab);
        StatusText = $"Encoding: {displayName}";
    }

    private static async Task<bool> ConfirmEncodingReloadAsync(
        Window owner,
        DocumentViewModel tab,
        string displayName)
    {
        var prompt = new Window
        {
            Title = "Reload Encoding",
            Width = 440,
            Height = 170,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false
        };
        var reload = new Button { Content = "Re-decode", Width = 100, IsDefault = true };
        var cancel = new Button { Content = "Cancel", Width = 90, IsCancel = true };
        var tcs = new TaskCompletionSource<bool>();
        reload.Click += (_, _) => { tcs.TrySetResult(true); prompt.Close(); };
        cancel.Click += (_, _) => { tcs.TrySetResult(false); prompt.Close(); };
        prompt.Closed += (_, _) => tcs.TrySetResult(false);
        prompt.Content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 12,
            Children =
            {
                new TextBlock
                {
                    Text =
                        $"Re-decode \"{Path.GetFileName(tab.FilePath) ?? tab.BaseTitle}\" as {displayName} and discard unsaved changes?",
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                },
                new StackPanel
                {
                    Orientation = Avalonia.Layout.Orientation.Horizontal,
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
                    Spacing = 8,
                    Children = { cancel, reload }
                }
            }
        };
        _ = prompt.ShowDialog(owner);
        return await tcs.Task;
    }

    [RelayCommand]
    private async Task Print()
    {
        if (SelectedTab == null)
            return;

        if (!OperatingSystem.IsWindows())
        {
            StatusText = "Print is only available on Windows";
            return;
        }

        var owner = GetHostWindow();
        if (owner == null)
            return;

        var printer = new PrintService();
        var printers = printer.GetPrinters();
        if (printers.Count == 0)
        {
            StatusText = "No printers found";
            return;
        }

        var dialog = new PrintWindow(printers);
        var ok = await dialog.ShowDialog<bool>(owner);
        if (!ok || string.IsNullOrWhiteSpace(dialog.SelectedPrinter))
            return;

        try
        {
            printer.PrintPlainText(
                SelectedTab.BaseTitle,
                SelectedTab.Text,
                dialog.SelectedPrinter,
                "Consolas",
                (float)Math.Clamp(SelectedTab.FontSize, 8, 18));
            StatusText = $"Sent to printer: {dialog.SelectedPrinter}";
        }
        catch (Exception ex)
        {
            StatusText = $"Print failed: {ex.Message}";
        }
    }

    private static void MarkDirtyForMetaChange(DocumentViewModel tab)
    {
        tab.IsDirty = true;
        if (!tab.Title.EndsWith('*'))
            tab.Title += "*";
    }
}
