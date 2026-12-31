using System.Windows.Input;
using x_pad.Services;
using x_pad.ViewModels;

namespace x_pad.Tests;

public class SplitDocumentViewModelTests
{
    private static DocumentViewModel UntitledWithText(string text)
    {
        var tab = new DocumentViewModel();
        tab.SetUntitled("Untitled 1");
        if (text.Length > 0)
            tab.Document.Insert(0, text);
        return tab;
    }

    [Fact]
    public void SharedDocument_IsTheTabDocumentInstance()
    {
        var tab = new DocumentViewModel();

        Assert.Same(tab.Document, tab.Split.SharedDocument);
        Assert.Same(tab, tab.Split.Tab);
    }

    [Fact]
    public void EditViaSecondaryPane_IsImmediatelyVisibleInPrimary()
    {
        var tab = UntitledWithText("hello");
        tab.Split.ToggleVertical();

        // Simulate typing in the secondary pane (same TextDocument instance).
        tab.Split.SharedDocument.Insert(tab.Split.SharedDocument.TextLength, " world");

        Assert.Equal("hello world", tab.Text);
        Assert.Equal("hello world", tab.Document.Text);
        Assert.True(tab.IsDirty);
    }

    [Fact]
    public void ToggleVertical_OpensAndClosesSplit_AndLegacyPropertiesFollow()
    {
        var tab = UntitledWithText("x");

        tab.Split.ToggleVertical();
        Assert.True(tab.Split.IsSplit);
        Assert.True(tab.IsSplit);
        Assert.Equal(SplitOrientation.Vertical, tab.Split.Orientation);
        Assert.True(tab.SplitVertical);

        tab.Split.ToggleVertical();
        Assert.False(tab.Split.IsSplit);
        Assert.False(tab.IsSplit);
    }

    [Fact]
    public void ToggleHorizontal_SwitchesOrientationWithoutClosing()
    {
        var tab = UntitledWithText("x");
        tab.Split.ToggleVertical();

        tab.Split.ToggleHorizontal();

        Assert.True(tab.Split.IsSplit);
        Assert.Equal(SplitOrientation.Horizontal, tab.Split.Orientation);
        Assert.False(tab.SplitVertical);
        Assert.False(tab.Split.SplitVertical);
    }

    [Fact]
    public void LegacyIsSplitAndSplitVertical_Set_SplitViewModel()
    {
        var tab = UntitledWithText("x");
        var raised = new List<string?>();
        tab.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        tab.SplitVertical = false;
        tab.IsSplit = true;

        Assert.True(tab.Split.IsSplit);
        Assert.Equal(SplitOrientation.Horizontal, tab.Split.Orientation);
        Assert.Contains(nameof(DocumentViewModel.IsSplit), raised);
        Assert.Contains(nameof(DocumentViewModel.SplitVertical), raised);
    }

    [Fact]
    public void CloseSecondary_PreservesDirtyTextAndUndoHistory()
    {
        var tab = UntitledWithText("draft");
        tab.Split.ToggleVertical();
        tab.Split.SharedDocument.Insert(tab.Split.SharedDocument.TextLength, " v2");

        Assert.True(tab.IsDirty);
        Assert.True(tab.Document.UndoStack.CanUndo);

        Assert.True(tab.Split.CloseSecondary());

        Assert.False(tab.Split.IsSplit);
        Assert.False(tab.IsSplit);
        Assert.Equal("draft v2", tab.Text);
        Assert.True(tab.IsDirty);
        Assert.True(tab.Document.UndoStack.CanUndo);

        tab.Document.UndoStack.Undo();
        Assert.Equal("draft", tab.Text);
    }

    [Fact]
    public void ClosePane_PrimaryWhileSplit_PreservesBufferAndPromotesSecondaryCursor()
    {
        var tab = UntitledWithText("one\ntwo\nthree");
        tab.Split.ToggleVertical();
        tab.Split.CaptureSecondaryView(3, 4, 120, 8);
        tab.Split.FocusPane(SplitPane.Secondary);

        Assert.True(tab.Split.ClosePane(SplitPane.Primary));

        Assert.False(tab.Split.IsSplit);
        Assert.Equal(SplitPane.Primary, tab.Split.ActivePane);
        Assert.Equal("one\ntwo\nthree", tab.Text);
        Assert.True(tab.IsDirty);
        Assert.True(tab.Document.UndoStack.CanUndo);
        Assert.Equal(3, tab.Split.PrimaryLine);
        Assert.Equal(4, tab.Split.PrimaryColumn);
        Assert.Equal(120, tab.Split.PrimaryVerticalOffset);
        Assert.Equal(8, tab.Split.PrimaryHorizontalOffset);
    }

    [Fact]
    public void ClosePane_WhenNotSplit_IsNoOp()
    {
        var tab = UntitledWithText("keep");

        Assert.False(tab.Split.ClosePane(SplitPane.Primary));
        Assert.False(tab.Split.ClosePane(SplitPane.Secondary));
        Assert.False(tab.Split.CloseSecondary());

        Assert.Equal("keep", tab.Text);
        Assert.True(tab.IsDirty);
    }

    [Fact]
    public async Task SaveViaSplit_MarksSharedBufferCleanForBothPanes()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xpad-split-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "note.txt");
        try
        {
            await File.WriteAllTextAsync(path, "on disk");
            var tab = new DocumentViewModel();
            tab.ApplySnapshot(new FileService().ReadFile(path), path);

            tab.Split.ToggleVertical();
            tab.Split.SharedDocument.Insert(tab.Split.SharedDocument.TextLength, " edited");
            Assert.True(tab.IsDirty);

            // Same write + clean path MainWindowViewModel.SaveTabAsync uses for the tab;
            // Split.MarkClean delegates to the single shared tab state.
            await new FileService().WriteFileAsync(
                path, tab.Text, tab.TextEncoding, tab.HasBom, tab.LineEndingKind);
            tab.Split.MarkClean(path);

            Assert.False(tab.IsDirty);
            Assert.True(tab.Document.UndoStack.IsOriginalFile);
            Assert.Equal("on disk edited", await File.ReadAllTextAsync(path));
            // Undo history survives the save (marking clean only moves the original point).
            Assert.True(tab.Document.UndoStack.CanUndo);
            Assert.True(tab.Split.IsSplit);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* ignore */ }
        }
    }

    [Fact]
    public void SynchronizeScroll_RequiresSplitAndToggle_ThenCopiesBothWays()
    {
        var tab = UntitledWithText("x");
        tab.Split.ToggleVertical();

        Assert.False(tab.Split.SynchronizeScroll(SplitPane.Primary, 100, 10));
        Assert.Equal(0, tab.Split.SecondaryVerticalOffset);

        tab.Split.SyncScroll = true;
        Assert.True(tab.Split.SynchronizeScroll(SplitPane.Primary, 100, 10));
        Assert.Equal(100, tab.Split.SecondaryVerticalOffset);
        Assert.Equal(10, tab.Split.SecondaryHorizontalOffset);

        Assert.True(tab.Split.SynchronizeScroll(SplitPane.Secondary, 40, 5));
        Assert.Equal(40, tab.Split.PrimaryVerticalOffset);
        Assert.Equal(5, tab.Split.PrimaryHorizontalOffset);
    }

    [Fact]
    public void SynchronizeScroll_WhenNotSplit_DoesNotApply()
    {
        var tab = UntitledWithText("x");
        tab.Split.SyncScroll = true;

        Assert.False(tab.Split.SynchronizeScroll(SplitPane.Primary, 100, 10));
        Assert.Equal(0, tab.Split.SecondaryVerticalOffset);
    }

    [Fact]
    public void SynchronizeCursor_RequiresSplitAndToggle_ThenCopiesBothWays()
    {
        var tab = UntitledWithText("one\ntwo");
        tab.Split.ToggleVertical();

        Assert.False(tab.Split.SynchronizeCursor(SplitPane.Primary, 2, 3));
        Assert.Equal(1, tab.Split.SecondaryLine);

        tab.Split.SyncCursor = true;
        Assert.True(tab.Split.SynchronizeCursor(SplitPane.Primary, 2, 3));
        Assert.Equal(2, tab.Split.SecondaryLine);
        Assert.Equal(3, tab.Split.SecondaryColumn);

        Assert.True(tab.Split.SynchronizeCursor(SplitPane.Secondary, 1, 2));
        Assert.Equal(1, tab.Split.PrimaryLine);
        Assert.Equal(2, tab.Split.PrimaryColumn);
    }

    [Fact]
    public void SynchronizeCursor_ClampsToValidPositions()
    {
        var tab = UntitledWithText("x");
        tab.Split.ToggleVertical();
        tab.Split.SyncCursor = true;

        Assert.True(tab.Split.SynchronizeCursor(SplitPane.Primary, 0, -5));

        Assert.Equal(1, tab.Split.SecondaryLine);
        Assert.Equal(1, tab.Split.SecondaryColumn);
    }

    [Fact]
    public void Session_RoundTripsSplitState()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xpad-split-session-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var sessionPath = Path.Combine(dir, "session.json");
        try
        {
            var service = new SessionService(sessionPath);
            service.SaveSession(new SessionState
            {
                Tabs =
                [
                    new SessionTabState
                    {
                        Path = "", Title = "Untitled 1", Text = "hi", IsDirty = true,
                        IsSplit = true, SplitVertical = false, SyncScroll = true, SyncCursor = true
                    }
                ]
            });

            var loaded = service.LoadSession();

            Assert.Single(loaded.Tabs);
            Assert.True(loaded.Tabs[0].IsSplit);
            Assert.False(loaded.Tabs[0].SplitVertical);
            Assert.True(loaded.Tabs[0].SyncScroll);
            Assert.True(loaded.Tabs[0].SyncCursor);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* ignore */ }
        }
    }

    [Theory]
    [InlineData("ToggleSplitVertical", "Ctrl+Alt+V", "ToggleSplitVerticalCommand")]
    [InlineData("ToggleSplitHorizontal", "Ctrl+Alt+H", "ToggleSplitHorizontalCommand")]
    [InlineData("CloseSplitEditor", "Ctrl+Alt+W", "CloseSplitEditorCommand")]
    [InlineData("ToggleSplitSyncScroll", "Ctrl+Alt+OemComma", "ToggleSplitSyncScrollCommand")]
    [InlineData("ToggleSplitSyncCursor", "Ctrl+Alt+OemPeriod", "ToggleSplitSyncCursorCommand")]
    [InlineData("FocusPrimarySplitPane", "Ctrl+Alt+Left", "FocusPrimarySplitPaneCommand")]
    [InlineData("FocusSecondarySplitPane", "Ctrl+Alt+Right", "FocusSecondarySplitPaneCommand")]
    public void Catalog_SplitBindings_MapToMainWindowCommands(string id, string gesture, string commandName)
    {
        Assert.Equal(gesture, KeyBindingCatalog.ResolveGesture(id, null));

        var def = Assert.Single(KeyBindingCatalog.All, d => d.Id == id);
        Assert.Equal(commandName, def.CommandName);

        var prop = typeof(MainWindowViewModel).GetProperty(commandName);
        Assert.NotNull(prop);
        Assert.True(typeof(ICommand).IsAssignableFrom(prop!.PropertyType));
    }

    [Fact]
    public void Catalog_SplitGestures_AreConflictFreeByDefault()
    {
        Assert.Null(KeyBindingCatalog.ValidateOverrides(null));
        Assert.Null(KeyBindingCatalog.ValidateOverrides(KeyBindingCatalog.VsCodePreset));
    }

    [Fact]
    public void Catalog_SplitGesture_CollidingOverride_IsRejected()
    {
        var overrides = new Dictionary<string, string> { ["SaveFile"] = "Ctrl+Alt+V" };

        var error = KeyBindingCatalog.ValidateOverrides(overrides);

        Assert.NotNull(error);
        Assert.Contains("Ctrl+Alt+V", error);
        Assert.Contains("Split editor vertical", error);
    }
}
