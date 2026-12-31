using System;
using AvaloniaEdit.Document;
using CommunityToolkit.Mvvm.ComponentModel;

namespace x_pad.ViewModels;

public enum SplitOrientation
{
    Vertical,
    Horizontal
}

public enum SplitPane
{
    Primary,
    Secondary
}

/// <summary>
/// Split-view state for one <see cref="DocumentViewModel"/> tab (FEAT-010).
/// Both panes render the tab's single <see cref="TextDocument"/> instance, so
/// edits, dirty state, and undo history are shared by construction — closing a
/// pane only changes this view state, never the buffer.
/// </summary>
public partial class SplitDocumentViewModel : ViewModelBase
{
    [ObservableProperty]
    private bool isSplit;

    [ObservableProperty]
    private SplitOrientation orientation = SplitOrientation.Vertical;

    [ObservableProperty]
    private bool syncScroll;

    [ObservableProperty]
    private bool syncCursor;

    [ObservableProperty]
    private SplitPane activePane = SplitPane.Primary;

    [ObservableProperty]
    private int primaryLine = 1;

    [ObservableProperty]
    private int primaryColumn = 1;

    [ObservableProperty]
    private double primaryVerticalOffset;

    [ObservableProperty]
    private double primaryHorizontalOffset;

    [ObservableProperty]
    private int secondaryLine = 1;

    [ObservableProperty]
    private int secondaryColumn = 1;

    [ObservableProperty]
    private double secondaryVerticalOffset;

    [ObservableProperty]
    private double secondaryHorizontalOffset;

    public SplitDocumentViewModel(DocumentViewModel document)
    {
        Tab = document ?? throw new ArgumentNullException(nameof(document));
    }

    /// <summary>The tab this split belongs to; owns the shared buffer and save state.</summary>
    public DocumentViewModel Tab { get; }

    /// <summary>Same instance for both panes (<c>Tab.Document</c>).</summary>
    public TextDocument SharedDocument => Tab.Document;

    /// <summary>Backward-compatible view of <see cref="Orientation"/> for existing bindings.</summary>
    public bool SplitVertical
    {
        get => Orientation == SplitOrientation.Vertical;
        set => Orientation = value ? SplitOrientation.Vertical : SplitOrientation.Horizontal;
    }

    public void ToggleVertical()
    {
        if (IsSplit && Orientation == SplitOrientation.Vertical)
        {
            CloseSecondary();
            return;
        }

        Orientation = SplitOrientation.Vertical;
        IsSplit = true;
    }

    public void ToggleHorizontal()
    {
        if (IsSplit && Orientation == SplitOrientation.Horizontal)
        {
            CloseSecondary();
            return;
        }

        Orientation = SplitOrientation.Horizontal;
        IsSplit = true;
    }

    /// <summary>Closes the secondary pane. The buffer, dirty state, and undo stack are untouched.</summary>
    /// <returns>True when a split pane was open.</returns>
    public bool CloseSecondary()
    {
        if (!IsSplit)
            return false;

        IsSplit = false;
        ActivePane = SplitPane.Primary;
        return true;
    }

    /// <summary>
    /// Closes one pane without discarding the buffer. Closing the secondary pane
    /// collapses to the primary pane; closing the primary pane while split promotes
    /// the secondary caret/scroll onto the remaining single pane. Closing the only
    /// pane is a tab close (dirty prompt lives in <c>MainWindowViewModel</c>) and is
    /// a no-op here.
    /// </summary>
    public bool ClosePane(SplitPane pane)
    {
        if (!IsSplit)
            return false;

        if (pane == SplitPane.Secondary)
            return CloseSecondary();

        PrimaryLine = SecondaryLine;
        PrimaryColumn = SecondaryColumn;
        PrimaryVerticalOffset = SecondaryVerticalOffset;
        PrimaryHorizontalOffset = SecondaryHorizontalOffset;
        return CloseSecondary();
    }

    public void FocusPane(SplitPane pane) => ActivePane = pane;

    /// <summary>Marks the shared buffer clean; both panes observe the same save state via <see cref="Tab"/>.</summary>
    public void MarkClean(string path) => Tab.MarkClean(path);

    /// <summary>
    /// Records the secondary pane's caret/scroll without sync propagation.
    /// Used by the editor view to persist per-pane view state.
    /// </summary>
    public void CaptureSecondaryView(int line, int column, double verticalOffset, double horizontalOffset)
    {
        SecondaryLine = Math.Max(1, line);
        SecondaryColumn = Math.Max(1, column);
        SecondaryVerticalOffset = Math.Max(0, verticalOffset);
        SecondaryHorizontalOffset = Math.Max(0, horizontalOffset);
    }

    /// <summary>Records the primary pane's caret/scroll without sync propagation.</summary>
    public void CapturePrimaryView(int line, int column, double verticalOffset, double horizontalOffset)
    {
        PrimaryLine = Math.Max(1, line);
        PrimaryColumn = Math.Max(1, column);
        PrimaryVerticalOffset = Math.Max(0, verticalOffset);
        PrimaryHorizontalOffset = Math.Max(0, horizontalOffset);
    }

    /// <summary>
    /// Copies scroll offsets to the opposite pane when <see cref="SyncScroll"/> is on.
    /// Returns true when the offsets were applied to the other pane's transport fields.
    /// </summary>
    public bool SynchronizeScroll(SplitPane source, double verticalOffset, double horizontalOffset)
    {
        if (!IsSplit || !SyncScroll)
            return false;

        verticalOffset = Math.Max(0, verticalOffset);
        horizontalOffset = Math.Max(0, horizontalOffset);
        if (source == SplitPane.Primary)
        {
            SecondaryVerticalOffset = verticalOffset;
            SecondaryHorizontalOffset = horizontalOffset;
        }
        else
        {
            PrimaryVerticalOffset = verticalOffset;
            PrimaryHorizontalOffset = horizontalOffset;
        }

        return true;
    }

    /// <summary>
    /// Copies the caret position to the opposite pane when <see cref="SyncCursor"/> is on.
    /// Returns true when the position was applied to the other pane's transport fields.
    /// </summary>
    public bool SynchronizeCursor(SplitPane source, int line, int column)
    {
        if (!IsSplit || !SyncCursor)
            return false;

        line = Math.Max(1, line);
        column = Math.Max(1, column);
        if (source == SplitPane.Primary)
        {
            SecondaryLine = line;
            SecondaryColumn = column;
        }
        else
        {
            PrimaryLine = line;
            PrimaryColumn = column;
        }

        return true;
    }

    partial void OnOrientationChanged(SplitOrientation value) =>
        OnPropertyChanged(nameof(SplitVertical));

    partial void OnIsSplitChanged(bool value)
    {
        if (!value)
            ActivePane = SplitPane.Primary;
    }
}
