using System;
using CommunityToolkit.Mvvm.Input;
using x_pad.Services;
using x_pad.Views;

namespace x_pad.ViewModels;

public partial class MainWindowViewModel
{

    [RelayCommand]
    private void DuplicateLine()
    {
        GetSelectedEditor()?.DuplicateLine();
        StatusText = "Line duplicated";
    }

    [RelayCommand]
    private void MoveLineUp()
    {
        GetSelectedEditor()?.MoveLineUp();
        StatusText = "Moved line up";
    }

    [RelayCommand]
    private void MoveLineDown()
    {
        GetSelectedEditor()?.MoveLineDown();
        StatusText = "Moved line down";
    }

    [RelayCommand]
    private void JumpToMatchingBracket()
    {
        GetSelectedEditor()?.JumpToMatchingBracket();
        StatusText = "Jumped to matching bracket";
    }

    [RelayCommand]
    private void AddNextOccurrence()
    {
        var count = GetSelectedEditor()?.AddNextOccurrence() ?? 0;
        StatusText = count > 0 ? $"Occurrences: {count}" : "No occurrence found";
    }

    [RelayCommand]
    private void SelectAllOccurrences()
    {
        var count = GetSelectedEditor()?.SelectAllOccurrences() ?? 0;
        StatusText = count > 0 ? $"Selected {count} occurrences" : "No occurrence found";
    }

    [RelayCommand]
    private void AddCaretAbove()
    {
        var count = GetSelectedEditor()?.AddCaretAbove() ?? 0;
        StatusText = count > 1 ? $"Carets: {count}" : "Enable true multi-cursor in Preferences → Editor";
    }

    [RelayCommand]
    private void AddCaretBelow()
    {
        var count = GetSelectedEditor()?.AddCaretBelow() ?? 0;
        StatusText = count > 1 ? $"Carets: {count}" : "Enable true multi-cursor in Preferences → Editor";
    }

    [RelayCommand]
    private void ColumnInsertCarets()
    {
        var count = GetSelectedEditor()?.ColumnInsertCarets() ?? 0;
        StatusText = count > 1 ? $"Column carets: {count}" : "Enable true multi-cursor in Preferences → Editor";
    }

    [RelayCommand]
    private void ToggleLineComment()
    {
        GetSelectedEditor()?.ToggleLineComment();
        StatusText = "Toggled line comment";
    }

    [RelayCommand]
    private void InsertDateTime()
    {
        // Windows Notepad F5 style: culture-aware short date + long time.
        var stamp = DateTime.Now.ToString("g");
        GetSelectedEditor()?.InsertTextAtCaret(stamp);
        StatusText = $"Inserted {stamp}";
    }

    [RelayCommand]
    private void UpperCase()
    {
        GetSelectedEditor()?.TransformSelectionCase(static s => s.ToUpperInvariant());
        StatusText = "Upper case";
    }

    [RelayCommand]
    private void LowerCase()
    {
        GetSelectedEditor()?.TransformSelectionCase(static s => s.ToLowerInvariant());
        StatusText = "Lower case";
    }

    [RelayCommand]
    private void TitleCase()
    {
        GetSelectedEditor()?.TransformSelectionCase(static s =>
            System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(s.ToLowerInvariant()));
        StatusText = "Title case";
    }

    [RelayCommand]
    private void SortLinesAscending()
    {
        GetSelectedEditor()?.SortLines(descending: false);
        StatusText = "Sorted lines A→Z";
    }

    [RelayCommand]
    private void SortLinesDescending()
    {
        GetSelectedEditor()?.SortLines(descending: true);
        StatusText = "Sorted lines Z→A";
    }

    [RelayCommand]
    private void JoinLines()
    {
        var joined = GetSelectedEditor()?.JoinLines() ?? 0;
        StatusText = joined == 0 ? "Nothing to join" : $"Joined {joined + 1} lines";
    }

    [RelayCommand]
    private void RemoveEmptyLines()
    {
        var count = GetSelectedEditor()?.RemoveEmptyLines() ?? 0;
        StatusText = count == 0 ? "No empty lines" : $"Removed {count} empty line(s)";
    }

    [RelayCommand]
    private void RemoveDuplicateLines()
    {
        var count = GetSelectedEditor()?.RemoveDuplicateLines() ?? 0;
        StatusText = count == 0 ? "No duplicate lines" : $"Removed {count} duplicate line(s)";
    }

    [RelayCommand]
    private void TrimTrailingWhitespace()
    {
        var count = GetSelectedEditor()?.TrimTrailingWhitespace() ?? 0;
        StatusText = count == 0 ? "No trailing whitespace" : $"Trimmed {count} line(s)";
    }

    [RelayCommand]
    private void ToggleBookmark()
    {
        var added = GetSelectedEditor()?.ToggleBookmark() == true;
        StatusText = added ? "Bookmark added" : "Bookmark removed";
    }

    [RelayCommand]
    private void NextBookmark()
    {
        StatusText = GetSelectedEditor()?.GoToNextBookmark() == true
            ? "Next bookmark"
            : "No bookmarks";
    }

    [RelayCommand]
    private void PreviousBookmark()
    {
        StatusText = GetSelectedEditor()?.GoToPreviousBookmark() == true
            ? "Previous bookmark"
            : "No bookmarks";
    }

    [RelayCommand]
    private void ClearBookmarks()
    {
        GetSelectedEditor()?.ClearBookmarks();
        StatusText = "Bookmarks cleared";
    }

    [RelayCommand]
    private void SelectCurrentLine()
    {
        GetSelectedEditor()?.SelectCurrentLine();
        SetTransientStatus("Line selected");
    }

    [RelayCommand]
    private void ExpandSelection()
    {
        GetSelectedEditor()?.ExpandSelection();
        SetTransientStatus("Expanded selection");
    }

    [RelayCommand]
    private void ShrinkSelection()
    {
        GetSelectedEditor()?.ShrinkSelection();
        SetTransientStatus("Shrunk selection");
    }

    [RelayCommand]
    private void TriggerCompletions()
    {
        GetSelectedEditor()?.TriggerWordCompletion();
        StatusText = "Completions";
    }

    [RelayCommand]
    private void TriggerAiCompletion()
    {
        // DocumentEditor owns status ("suggesting…", errors, accept hint).
        GetSelectedEditor()?.TriggerAiCompletion();
    }

    [RelayCommand]
    private void Undo() => GetSelectedEditor()?.TextEditorControl?.Undo();

    [RelayCommand]
    private void Redo() => GetSelectedEditor()?.TextEditorControl?.Redo();

    [RelayCommand]
    private void Cut() => GetSelectedEditor()?.TextEditorControl?.Cut();

    [RelayCommand]
    private void Copy() => GetSelectedEditor()?.TextEditorControl?.Copy();

    [RelayCommand]
    private void Paste() => GetSelectedEditor()?.TextEditorControl?.Paste();

    [RelayCommand]
    private void SelectAll() => GetSelectedEditor()?.TextEditorControl?.SelectAll();

    [RelayCommand]
    private void InvertSelection()
    {
        GetSelectedEditor()?.InvertCurrentSelection();
        StatusText = "Invert selection";
    }

    [RelayCommand]
    private void SearchWeb()
    {
        var query = GetSelectedEditor()?.GetSearchQuery() ?? "";
        if (SearchWebHelper.TryOpen(query, out var error))
        {
            StatusText = "Opened web search";
            return;
        }

        StatusText = string.IsNullOrEmpty(error) ? "Search Web failed" : error;
    }
}
