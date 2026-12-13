using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using x_pad.Services;
using x_pad.Services.Lsp;
using x_pad.Views;

namespace x_pad.ViewModels;

public partial class MainWindowViewModel
{

    private void OnLspDiagnostics(string uri, IReadOnlyList<LspDiagnostic> diagnostics)
    {
        Dispatcher.UIThread.Post(() =>
        {
            ProblemsTool.Problems.SetDiagnostics(uri, diagnostics);

            if (SelectedTab?.FilePath == null)
                return;

            var selectedUri = new Uri(Path.GetFullPath(SelectedTab.FilePath)).AbsoluteUri;
            if (!string.Equals(selectedUri, uri, StringComparison.OrdinalIgnoreCase))
                return;

            _selectedTabDiagnostics = diagnostics;
            SetStatusBaseline(diagnostics.Count == 0
                ? (_workspace.Root == null
                    ? "Ready"
                    : $"Folder: {Path.GetFileName(_workspace.Root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))}")
                : $"{diagnostics.Count} diagnostic(s) — {diagnostics[0].Message}");
        });
    }

    private async Task NavigateToProblemAsync(ProblemEntry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.FilePath) || !File.Exists(entry.FilePath))
        {
            StatusText = "Problem target not on disk";
            return;
        }

        await OpenFileFromPath(entry.FilePath, entry.Line + 1, entry.Character + 1);
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        var length = Math.Max(1, entry.EndCharacter - entry.Character);
        if (entry.EndLine != entry.Line)
            length = 1;
        GetSelectedEditor()?.GoToMatch(entry.Line + 1, entry.Character + 1, length);
        StatusText = $"Problem: {entry.FileName}:{entry.Line + 1}";
    }

    [RelayCommand]
    private void TriggerSignatureHelp()
    {
        GetSelectedEditor()?.TriggerSignatureHelp();
    }

    [RelayCommand]
    private async Task FormatDocument()
    {
        if (SelectedTab == null)
            return;

        var command = _settingsService.Current.FormatCommand;
        if (!string.IsNullOrWhiteSpace(command))
        {
            // Persist first so the external tool can read the file; skip format-on-save to avoid a double run.
            if (string.IsNullOrWhiteSpace(SelectedTab.FilePath) || SelectedTab.IsDirty)
            {
                if (!await SaveTabAsync(SelectedTab, runFormatOnSave: false))
                    return;
            }

            await TryFormatTabAsync(SelectedTab, onlyIfFormatOnSave: false);
            return;
        }

        await TryLspFormatTabAsync(SelectedTab, interactive: true);
    }

    /// <summary>
    /// Apply <c>textDocument/formatting</c> to the open buffer. Returns true when edits were applied.
    /// </summary>
    private async Task<bool> TryLspFormatTabAsync(DocumentViewModel tab, bool interactive)
    {
        if (string.IsNullOrWhiteSpace(tab.FilePath))
        {
            if (interactive)
                StatusText = "Save the file to format via language server";
            return false;
        }

        if (tab.IsLargeFile)
        {
            if (interactive)
                StatusText = "Format Document disabled for large files";
            return false;
        }

        if (tab.IsReadOnly)
        {
            if (interactive)
                StatusText = "Format Document blocked — buffer is read-only";
            return false;
        }

        var settings = _settingsService.Current;
        if (!FormatCommandHelper.MatchesExtension(tab.FilePath, settings.FormatExtensions))
        {
            if (interactive)
                StatusText = "File extension excluded from formatting";
            return false;
        }

        var probe = LanguageHelper.GetProbePath(tab.FilePath, tab.LanguageOverrideExtension);
        var languageId = LanguageHelper.GetLspLanguageId(probe);
        var client = await _lspManager.GetClientAsync(languageId, tab.FilePath);
        if (client == null)
        {
            if (interactive)
                StatusText = "No language server for this file — set a format command in Preferences";
            return false;
        }

        if (!client.SupportsDocumentFormatting)
        {
            if (interactive)
                StatusText = "Document formatting not supported by language server";
            return false;
        }

        var uri = new Uri(Path.GetFullPath(tab.FilePath)).AbsoluteUri;
        if (interactive)
            StatusText = $"Formatting {Path.GetFileName(tab.FilePath)}…";

        var tabSize = Math.Max(1, settings.TabSize);
        var edits = await client.FormatDocumentAsync(uri, tabSize, tab.InsertSpaces);
        if (edits == null)
        {
            if (interactive)
                StatusText = "Format failed";
            return false;
        }

        if (edits.Count == 0)
        {
            if (interactive)
                StatusText = "Already formatted";
            return false;
        }

        var ordered = edits
            .OrderByDescending(e => e.StartLine)
            .ThenByDescending(e => e.StartCharacter)
            .ToList();

        try
        {
            LspWorkspaceEditApplier.ApplyToDocument(tab.Document, ordered);
            if (interactive)
                StatusText = $"Formatted {Path.GetFileName(tab.FilePath)} via LSP";
            return true;
        }
        catch (Exception ex)
        {
            if (interactive)
                StatusText = $"Format failed: {ex.Message}";
            return false;
        }
    }

    [RelayCommand]
    private async Task GoToDefinition()
    {
        if (SelectedTab?.FilePath == null)
        {
            StatusText = "Save the file to use Go to Definition";
            return;
        }

        if (SelectedTab.IsLargeFile)
        {
            StatusText = "Go to Definition disabled for large files";
            return;
        }

        var probe = LanguageHelper.GetProbePath(SelectedTab.FilePath, SelectedTab.LanguageOverrideExtension);
        var languageId = LanguageHelper.GetLspLanguageId(probe);
        var client = await _lspManager.GetClientAsync(languageId, SelectedTab.FilePath);
        if (client == null)
        {
            StatusText = "No language server for this file";
            return;
        }

        var uri = new Uri(Path.GetFullPath(SelectedTab.FilePath)).AbsoluteUri;
        var locations = await client.DefinitionAsync(
            uri,
            Math.Max(0, SelectedTab.LineNumber - 1),
            Math.Max(0, SelectedTab.ColumnNumber - 1));

        if (locations.Count == 0)
        {
            StatusText = "No definition found";
            return;
        }

        if (!await JumpToLspLocationAsync(locations[0], "Definition"))
            StatusText = "Definition target not on disk";
    }

    [RelayCommand]
    private async Task FindReferences()
    {
        if (SelectedTab?.FilePath == null)
        {
            StatusText = "Save the file to use Find References";
            return;
        }

        if (SelectedTab.IsLargeFile)
        {
            StatusText = "Find References disabled for large files";
            return;
        }

        var owner = GetHostWindow();
        if (owner == null)
            return;

        var probe = LanguageHelper.GetProbePath(SelectedTab.FilePath, SelectedTab.LanguageOverrideExtension);
        var languageId = LanguageHelper.GetLspLanguageId(probe);
        var client = await _lspManager.GetClientAsync(languageId, SelectedTab.FilePath);
        if (client == null)
        {
            StatusText = "No language server for this file";
            return;
        }

        var uri = new Uri(Path.GetFullPath(SelectedTab.FilePath)).AbsoluteUri;
        var locations = await client.ReferencesAsync(
            uri,
            Math.Max(0, SelectedTab.LineNumber - 1),
            Math.Max(0, SelectedTab.ColumnNumber - 1));

        if (locations.Count == 0)
        {
            StatusText = "No references found";
            return;
        }

        if (locations.Count == 1)
        {
            if (!await JumpToLspLocationAsync(locations[0], "Reference"))
                StatusText = "Reference target not on disk";
            return;
        }

        var dialog = new FindReferencesWindow(locations);
        var hit = await dialog.ShowDialog<ReferenceHit?>(owner);
        if (hit == null)
            return;

        if (!await JumpToLspLocationAsync(hit.Location, "Reference"))
            StatusText = "Reference target not on disk";
    }

    [RelayCommand]
    private async Task GoToSymbolInWorkspace()
    {
        if (SelectedTab?.FilePath == null)
        {
            StatusText = "Save the file to use Go to Symbol";
            return;
        }

        if (SelectedTab.IsLargeFile)
        {
            StatusText = "Go to Symbol disabled for large files";
            return;
        }

        var owner = GetHostWindow();
        if (owner == null)
            return;

        var probe = LanguageHelper.GetProbePath(SelectedTab.FilePath, SelectedTab.LanguageOverrideExtension);
        var languageId = LanguageHelper.GetLspLanguageId(probe);
        var client = await _lspManager.GetClientAsync(languageId, SelectedTab.FilePath);
        if (client == null)
        {
            StatusText = "No language server for this file";
            return;
        }

        if (!client.SupportsWorkspaceSymbol)
        {
            StatusText = "Workspace symbols not supported by this language server";
            return;
        }

        var query = GetSelectedEditor()?.GetWordAtCaret()?.Trim() ?? "";
        var prompt = new GoToSymbolQueryWindow(query);
        var confirmed = await prompt.ShowDialog<bool?>(owner);
        if (confirmed != true)
            return;
        query = prompt.Query;

        StatusText = "Searching symbols…";
        var symbols = await client.WorkspaceSymbolsAsync(query);
        if (symbols.Count == 0)
        {
            StatusText = string.IsNullOrEmpty(query)
                ? "No workspace symbols"
                : $"No symbols matching '{query}'";
            return;
        }

        LspWorkspaceSymbol chosen;
        if (symbols.Count == 1)
        {
            chosen = symbols[0];
        }
        else
        {
            var dialog = new WorkspaceSymbolsWindow(symbols);
            var hit = await dialog.ShowDialog<WorkspaceSymbolHit?>(owner);
            if (hit == null)
                return;
            chosen = hit.Symbol;
        }

        await JumpToWorkspaceSymbolAsync(client, chosen);
    }

    private async Task JumpToWorkspaceSymbolAsync(LspClient client, LspWorkspaceSymbol symbol)
    {
        var target = symbol;
        var openedAtOrigin = false;

        if (!symbol.HasRange && client.SupportsWorkspaceSymbolResolve)
        {
            StatusText = "Resolving symbol…";
            var resolved = await client.ResolveWorkspaceSymbolAsync(symbol);
            if (resolved is { HasRange: true })
            {
                target = resolved;
            }
            else
            {
                openedAtOrigin = true;
            }
        }
        else if (!symbol.HasRange)
        {
            openedAtOrigin = true;
        }

        if (!await JumpToLspLocationAsync(target.Location, "Symbol"))
        {
            StatusText = "Symbol target not on disk";
            return;
        }

        if (openedAtOrigin)
            StatusText = "Symbol: opened at start of file (no range)";
    }

    private async Task<bool> JumpToLspLocationAsync(LspLocation target, string label)
    {
        var path = LspNavigationParser.TryUriToLocalPath(target.Uri);
        if (path == null || !File.Exists(path))
            return false;

        await OpenFileFromPath(path, target.Line + 1, target.Character + 1);
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        GetSelectedEditor()?.GoToMatch(
            target.Line + 1,
            target.Character + 1,
            Math.Max(1, target.EndCharacter - target.Character));
        StatusText = $"{label}: {Path.GetFileName(path)}:{target.Line + 1}";
        return true;
    }

    [RelayCommand]
    private async Task ShowDocumentOutline()
    {
        if (SelectedTab?.FilePath == null)
        {
            StatusText = "Save the file to use Outline";
            return;
        }

        if (SelectedTab.IsLargeFile)
        {
            StatusText = "Outline disabled for large files";
            return;
        }

        var owner = GetHostWindow();
        if (owner == null)
            return;

        var probe = LanguageHelper.GetProbePath(SelectedTab.FilePath, SelectedTab.LanguageOverrideExtension);
        var languageId = LanguageHelper.GetLspLanguageId(probe);
        var client = await _lspManager.GetClientAsync(languageId, SelectedTab.FilePath);
        if (client == null)
        {
            StatusText = "No language server for this file";
            return;
        }

        var uri = new Uri(Path.GetFullPath(SelectedTab.FilePath)).AbsoluteUri;
        var symbols = await client.DocumentSymbolsAsync(uri);
        var dialog = new DocumentOutlineWindow(symbols);
        var picked = await dialog.ShowDialog<LspDocumentSymbol?>(owner);
        if (picked == null)
            return;

        GetSelectedEditor()?.GoToMatch(picked.Line, picked.Character, 1);
        StatusText = $"Outline: {picked.Name}";
    }

    [RelayCommand]
    private async Task ShowCodeActions()
    {
        if (SelectedTab?.FilePath == null)
        {
            StatusText = "Save the file to use Code Actions";
            return;
        }

        if (SelectedTab.IsLargeFile)
        {
            StatusText = "Code Actions disabled for large files";
            return;
        }

        if (SelectedTab.IsReadOnly)
        {
            StatusText = "Code Actions blocked — buffer is read-only";
            return;
        }

        var owner = GetHostWindow();
        if (owner == null)
            return;

        var editor = GetSelectedEditor();
        if (editor == null ||
            !editor.TryGetLspRange(out var startLine, out var startCharacter, out var endLine, out var endCharacter))
        {
            StatusText = "No editor selection for Code Actions";
            return;
        }

        var probe = LanguageHelper.GetProbePath(SelectedTab.FilePath, SelectedTab.LanguageOverrideExtension);
        var languageId = LanguageHelper.GetLspLanguageId(probe);
        var client = await _lspManager.GetClientAsync(languageId, SelectedTab.FilePath);
        if (client == null)
        {
            StatusText = "No language server for this file";
            return;
        }

        var uri = new Uri(Path.GetFullPath(SelectedTab.FilePath)).AbsoluteUri;
        StatusText = "Fetching code actions…";
        var actions = await client.CodeActionsAsync(
            uri,
            startLine,
            startCharacter,
            endLine,
            endCharacter,
            _selectedTabDiagnostics);

        if (actions.Count == 0)
        {
            StatusText = "No code actions";
            return;
        }

        var dialog = new CodeActionsWindow(actions);
        var picked = await dialog.ShowDialog<LspCodeAction?>(owner);
        if (picked == null)
            return;

        var edit = picked.Edit;
        var command = picked.Command;
        if ((edit == null || command == null) &&
            client.SupportsCodeActionResolve &&
            picked.Raw != null)
        {
            StatusText = "Resolving code action…";
            var resolved = await client.ResolveCodeActionAsync(picked);
            if (resolved != null)
            {
                edit ??= resolved.Edit;
                command ??= resolved.Command;
            }
        }

        if (edit == null && command == null)
        {
            StatusText = "Code action has no text edits or command";
            return;
        }

        var docsTouched = 0;
        var resourceOps = 0;

        // LSP: apply edit first, then execute command.
        if (edit != null)
        {
            var result = await ApplyWorkspaceEditGuardedAsync(edit);
            if (result.Errors.Count > 0)
            {
                StatusText = result.Errors[0];
                return;
            }

            docsTouched += result.DocumentsTouched;
            resourceOps += result.ResourceOperationsApplied;
        }

        if (command != null)
        {
            StatusText = $"Running: {picked.Title}…";
            var commandEdit = await client.ExecuteCommandAsync(command);
            if (commandEdit != null)
            {
                var result = await ApplyWorkspaceEditGuardedAsync(commandEdit);
                if (result.Errors.Count > 0)
                {
                    StatusText = result.Errors[0];
                    return;
                }

                docsTouched += result.DocumentsTouched;
                resourceOps += result.ResourceOperationsApplied;
            }

            await client.WaitForPendingApplyEditsAsync(TimeSpan.FromSeconds(2));
        }

        var total = docsTouched + resourceOps;
        StatusText = total <= 1
            ? $"Applied: {picked.Title}"
            : $"Applied: {picked.Title} ({Math.Max(docsTouched, 1)} file(s))";
    }

    private async Task<bool> OnLspApplyEditRequestedAsync(LspWorkspaceEdit edit)
    {
        // Read loop is off the UI thread; TextDocument / tabs must be touched on the UI thread.
        return await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            var result = await ApplyWorkspaceEditGuardedAsync(edit);
            return result.Errors.Count == 0;
        });
    }

    private async Task<LspApplyEditResult> ApplyWorkspaceEditGuardedAsync(LspWorkspaceEdit edit)
    {
        await _lspEditGate.WaitAsync();
        try
        {
            return await ApplyWorkspaceEditAsync(edit);
        }
        finally
        {
            _lspEditGate.Release();
        }
    }

    [RelayCommand]
    private async Task RenameSymbol()
    {
        if (SelectedTab?.FilePath == null)
        {
            StatusText = "Save the file to use Rename Symbol";
            return;
        }

        if (SelectedTab.IsLargeFile)
        {
            StatusText = "Rename Symbol disabled for large files";
            return;
        }

        if (SelectedTab.IsReadOnly)
        {
            StatusText = "Rename Symbol blocked — buffer is read-only";
            return;
        }

        var owner = GetHostWindow();
        if (owner == null)
            return;

        var editor = GetSelectedEditor();
        if (editor == null)
        {
            StatusText = "No editor for Rename Symbol";
            return;
        }

        var line = Math.Max(0, SelectedTab.LineNumber - 1);
        var character = Math.Max(0, SelectedTab.ColumnNumber - 1);

        var probe = LanguageHelper.GetProbePath(SelectedTab.FilePath, SelectedTab.LanguageOverrideExtension);
        var languageId = LanguageHelper.GetLspLanguageId(probe);
        var client = await _lspManager.GetClientAsync(languageId, SelectedTab.FilePath);
        if (client == null)
        {
            StatusText = "No language server for this file";
            return;
        }

        if (!client.SupportsRename)
        {
            StatusText = "Rename not supported by language server";
            return;
        }

        var uri = new Uri(Path.GetFullPath(SelectedTab.FilePath)).AbsoluteUri;
        StatusText = "Preparing rename…";
        var prepare = await client.PrepareRenameAsync(uri, line, character);
        if (!prepare.Allowed)
        {
            StatusText = "Cannot rename here";
            return;
        }

        string placeholder;
        if (prepare.UseDefaultBehavior)
        {
            placeholder = editor.GetWordAtCaret();
        }
        else if (!string.IsNullOrEmpty(prepare.Placeholder))
        {
            placeholder = prepare.Placeholder!;
        }
        else
        {
            placeholder = editor.GetTextInLspRange(
                               prepare.StartLine,
                               prepare.StartCharacter,
                               prepare.EndLine,
                               prepare.EndCharacter)
                           ?? editor.GetWordAtCaret();
        }

        if (string.IsNullOrWhiteSpace(placeholder))
        {
            StatusText = "No symbol at caret to rename";
            return;
        }

        var dialog = new RenameSymbolWindow(placeholder);
        var accepted = await dialog.ShowDialog<bool>(owner);
        if (!accepted || string.IsNullOrWhiteSpace(dialog.NewName))
            return;

        if (string.Equals(dialog.NewName, placeholder, StringComparison.Ordinal))
        {
            StatusText = "Name unchanged";
            return;
        }

        StatusText = "Renaming…";
        var edit = await client.RenameAsync(uri, line, character, dialog.NewName!);
        if (edit == null)
        {
            StatusText = "Rename returned no text edits";
            return;
        }

        var result = await ApplyWorkspaceEditGuardedAsync(edit);

        if (result.Errors.Count > 0)
        {
            StatusText = result.Errors[0];
            return;
        }

        StatusText = result.DocumentsTouched == 1
            ? $"Renamed to {dialog.NewName}"
            : $"Renamed to {dialog.NewName} ({result.DocumentsTouched} files)";
    }

    private Task<LspApplyEditResult> ApplyWorkspaceEditAsync(LspWorkspaceEdit edit) =>
        LspWorkspaceEditApplier.ApplyAsync(
            edit,
            path =>
            {
                var tab = Tabs.FirstOrDefault(t =>
                    t.FilePath != null &&
                    string.Equals(t.FilePath, path, StringComparison.OrdinalIgnoreCase));
                return tab?.Document;
            },
            _fileService,
            path => OpenFileFromPath(path),
            _workspace.Root,
            RetargetOpenTabPath,
            CloseOpenTabForDeletedPath);

    private void RetargetOpenTabPath(string oldPath, string newPath)
    {
        var tab = Tabs.FirstOrDefault(t =>
            t.FilePath != null &&
            string.Equals(t.FilePath, oldPath, StringComparison.OrdinalIgnoreCase));
        tab?.RetargetPath(newPath);
        SyncFileWatchers();
    }

    private void CloseOpenTabForDeletedPath(string path)
    {
        var tab = Tabs.FirstOrDefault(t =>
            t.FilePath != null &&
            string.Equals(t.FilePath, path, StringComparison.OrdinalIgnoreCase));
        if (tab == null)
            return;

        RememberClosedTab(tab);
        var index = Tabs.IndexOf(tab);
        Tabs.Remove(tab);

        if (Tabs.Count == 0)
            NewTab();
        else if (SelectedTab == null || !Tabs.Contains(SelectedTab))
            SelectedTab = Tabs[Math.Max(0, Math.Min(index, Tabs.Count - 1))];

        SyncFileWatchers();
        SaveSession();
    }
}
