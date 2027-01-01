using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dock.Avalonia.Controls;
using Dock.Model.Avalonia.Controls;
using Dock.Model.Controls;
using Dock.Model.Core;
using Dock.Model.Core.Events;
using x_pad.Models;
using x_pad.Services;
using x_pad.Services.Lsp;
using x_pad.ViewModels.Dock;
using x_pad.Views;

namespace x_pad.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{

    private readonly FileService _fileService = new();

    private readonly SessionService _sessionService = new();

    private readonly FormatService _formatService = new();

    private readonly RecoveryService _recoveryService = new();

    private readonly OpenFileWatcher _fileWatcher = new();

    private readonly WorkspaceService _workspace = new();

    private readonly SettingsService _settingsService;

    private readonly LspManager _lspManager;

    private readonly FileTreeViewModel _fileTree;

    private readonly DispatcherTimer _autosaveTimer;

    private readonly DispatcherTimer _recoveryTimer;

    private readonly DispatcherTimer _sessionSaveTimer;

    private readonly DispatcherTimer _statusRestoreTimer;

    private readonly DispatcherTimer _watcherDebounceTimer;

    private readonly List<ClosedTabSnapshot> _closedTabs = new();

    private readonly Dictionary<string, int> _recoverySavedVersions = new(StringComparer.Ordinal);

    private readonly HashSet<string> _pendingWatcherPaths = new(StringComparer.OrdinalIgnoreCase);

    private readonly HashSet<string> _deferredExternalCheckPaths = new(StringComparer.OrdinalIgnoreCase);

    private readonly HashSet<string> _acknowledgedMissingPaths = new(StringComparer.OrdinalIgnoreCase);

    private readonly SemaphoreSlim _lspEditGate = new(1, 1);

    private const int MaxClosedTabs = 20;

    private int _untitledCount;

    private bool _autosaveRunning;

    private int _externalChangeGate;

    private bool _recoveryPromptScheduled;

    private string _statusBaseline = "Ready";

    private SessionState? _pendingSession;

    private bool _restoringSession;

    private int _sessionRestoreGeneration;

    private IReadOnlyList<LspDiagnostic> _selectedTabDiagnostics = [];

    private readonly DockLayoutService _dockLayout = new();

    private DockControl? _dockControl;

    private IFactory? _dockFactory;

    private bool _syncingPanelVisibility;

    private sealed class ClosedTabSnapshot
    {
        public string? FilePath { get; init; }
        public string Title { get; init; } = "Untitled";
        public string? Text { get; init; }
        public bool WasDirty { get; init; }
        public string? LanguageOverrideExtension { get; init; }
        public LineEndingKind LineEndingKind { get; init; }
        public string EncodingName { get; init; } = "UTF-8";
        public bool HasBom { get; init; }
        public Encoding? TextEncoding { get; init; }
        public bool InsertSpaces { get; init; } = true;
        public int Line { get; init; } = 1;
        public int Column { get; init; } = 1;
        public bool IsPinned { get; init; }
        public bool IsSplit { get; init; }
        public bool SplitVertical { get; init; } = true;
        public bool SyncScroll { get; init; }
        public bool SyncCursor { get; init; }
    }

    public ObservableCollection<DocumentViewModel> Tabs { get; } = new();

    [ObservableProperty]
    private DocumentViewModel? selectedTab;

    [ObservableProperty]
    private string statusText = "Ready";

    [ObservableProperty]
    private bool wordWrap;

    [ObservableProperty]
    private bool showWhitespace;

    [ObservableProperty]
    private bool alwaysOnTop;

    [ObservableProperty]
    private bool isTerminalVisible;

    [ObservableProperty]
    private bool isExplorerVisible;

    [ObservableProperty]
    private bool isDebugVisible;

    [ObservableProperty]
    private bool isProblemsVisible;

    [ObservableProperty]
    private string theme = "Dark";

    public FileTreeViewModel FileTree => _fileTree;

    public ExplorerToolViewModel ExplorerTool { get; } = new();

    public TerminalToolViewModel TerminalTool { get; } = new();

    public DebugToolViewModel DebugTool { get; } = new();

    public ProblemsToolViewModel ProblemsTool { get; } = new();

    public WorkspaceService Workspace => _workspace;

    public string? WorkspaceRoot => _workspace.Root;

    private readonly UpdateService _updateService = new();

    private bool _startupUpdateScheduled;

    private bool _suppressViewStatus;

    private DocumentViewModel? _splitHookTab;

    private PropertyChangedEventHandler? _splitHookHandler;

    private SplitDocumentViewModel? _splitHookSplit;

    private PropertyChangedEventHandler? _splitHookSplitHandler;

    public ObservableCollection<string> RecentFiles { get; } = new();

    public ObservableCollection<FavoriteMenuItem> FavoriteMenuItems { get; } = new();

    public ObservableCollection<NamedSessionMenuItem> NamedSessionMenuItems { get; } = new();

    public ObservableCollection<CustomThemeMenuItem> CustomThemes { get; } = new();

    public bool HasCustomThemes => CustomThemes.Count > 0;

    public event EventHandler? RecentFilesChanged;

    public SettingsService Settings => _settingsService;

    public LspManager Lsp => _lspManager;

    public bool IsSplitVerticalActive =>
        SelectedTab is { IsSplit: true, SplitVertical: true };

    public bool IsSplitHorizontalActive =>
        SelectedTab is { IsSplit: true, SplitVertical: false };

    public bool IsSplitSyncScrollActive =>
        SelectedTab is { IsSplit: true, Split.SyncScroll: true };

    public bool IsSplitSyncCursorActive =>
        SelectedTab is { IsSplit: true, Split.SyncCursor: true };

    public bool IsThemeDark
    {
        get => string.Equals(Theme, "Dark", StringComparison.OrdinalIgnoreCase);
        set { if (value) ApplyTheme("Dark"); }
    }

    public bool IsThemeLight
    {
        get => string.Equals(Theme, "Light", StringComparison.OrdinalIgnoreCase);
        set { if (value) ApplyTheme("Light"); }
    }

    public bool IsThemeSystem
    {
        get => string.Equals(Theme, "System", StringComparison.OrdinalIgnoreCase);
        set { if (value) ApplyTheme("System"); }
    }

    public bool IsThemeMonokai
    {
        get => string.Equals(Theme, "Monokai", StringComparison.OrdinalIgnoreCase);
        set { if (value) ApplyTheme("Monokai"); }
    }

    public bool IsThemeHacker
    {
        get => string.Equals(Theme, "Hacker", StringComparison.OrdinalIgnoreCase);
        set { if (value) ApplyTheme("Hacker"); }
    }

    public bool IsThemeAmoled
    {
        get => string.Equals(Theme, "Amoled", StringComparison.OrdinalIgnoreCase);
        set { if (value) ApplyTheme("Amoled"); }
    }

    public bool IsThemeGithub
    {
        get => string.Equals(Theme, "Github", StringComparison.OrdinalIgnoreCase);
        set { if (value) ApplyTheme("Github"); }
    }

    /// <param name="restoreSession">
    /// When false (File → New Window), start with a blank tab and skip session/crash-recovery ownership.
    /// </param>
    public MainWindowViewModel(
        string[]? args = null,
        SettingsService? settings = null,
        bool restoreSession = true)
    {
        _settingsService = settings ?? new SettingsService();
        _lspManager = new LspManager(_settingsService, () => _workspace.Root);
        _lspManager.DiagnosticsReceived += OnLspDiagnostics;
        _lspManager.ApplyEditRequested += OnLspApplyEditRequestedAsync;
        _fileTree = new FileTreeViewModel(
            _workspace,
            () => _settingsService.Current.WorkspaceExcludeNames is { Count: > 0 } names
                ? names
                : WorkspaceService.DefaultExcludeNames.ToList());
        _workspace.Changed += OnWorkspaceChanged;
        _suppressViewStatus = true;
        WordWrap = _settingsService.Current.WordWrap;
        ShowWhitespace = _settingsService.Current.ShowWhitespace;
        Theme = _settingsService.Current.Theme;
        _suppressViewStatus = false;
        RefreshRecentFiles();
        RefreshFavoriteFiles();
        RefreshNamedSessions();
        RefreshCustomThemes();
        EditorThemeService.Store.Changed += OnCustomThemeLibraryChanged;

        EditorThemeService.ApplyAppTheme(_settingsService.Current.Theme);
        PersistResolvedTheme();

        // Must exist before OpenWorkspace / session restore — those call SetStatusBaseline via OnWorkspaceChanged.
        _statusRestoreTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _statusRestoreTimer.Tick += (_, _) =>
        {
            _statusRestoreTimer.Stop();
            StatusText = _statusBaseline;
        };

        var openedFromArgs = false;
        foreach (var folder in CliArgs.ResolveWorkspacePaths(args))
        {
            if (OpenWorkspace(folder))
                openedFromArgs = true;
        }

        foreach (var path in CliArgs.ResolveFilePaths(args))
        {
            OpenFileSync(path);
            openedFromArgs = true;
        }

        if (!openedFromArgs)
        {
            TryRestoreLastWorkspace();
            if (restoreSession)
                ScheduleSessionRestore();
        }

        if (Tabs.Count == 0)
            NewTab();

        _autosaveTimer = new DispatcherTimer();
        _autosaveTimer.Tick += async (_, _) => await AutosaveTickAsync();
        ConfigureAutosaveTimer();
        _settingsService.Changed += ConfigureAutosaveTimer;

        _sessionSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _sessionSaveTimer.Tick += (_, _) => FlushSaveSession(background: true);

        _watcherDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _watcherDebounceTimer.Tick += (_, _) => FlushPendingWatcherChecks();

        _fileWatcher.FileChanged += OnWatchedFileChanged;
        SyncFileWatchers();

        if (restoreSession)
        {
            _recoveryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _recoveryTimer.Tick += (_, _) => PersistRecoverySnapshots();
            _recoveryTimer.Start();
            ScheduleRecoveryPrompt();
        }
        else
        {
            _recoveryTimer = new DispatcherTimer();
        }
    }

    private void SetStatusBaseline(string text)
    {
        _statusBaseline = text;
        _statusRestoreTimer.Stop();
        StatusText = text;
    }

    private void SetTransientStatus(string text)
    {
        StatusText = text;
        _statusRestoreTimer.Stop();
        _statusRestoreTimer.Start();
    }

    partial void OnWordWrapChanged(bool value)
    {
        _settingsService.Update(s => s.WordWrap = value);
        if (!_suppressViewStatus)
            SetTransientStatus(value ? "Word Wrap: On" : "Word Wrap: Off");
    }

    partial void OnShowWhitespaceChanged(bool value)
    {
        _settingsService.Update(s => s.ShowWhitespace = value);
        if (!_suppressViewStatus)
            SetTransientStatus(value ? "Whitespace: On" : "Whitespace: Off");
    }

    partial void OnAlwaysOnTopChanged(bool value)
    {
        if (!_suppressViewStatus)
            SetTransientStatus(value ? "Always on Top: On" : "Always on Top: Off");
    }

    partial void OnIsExplorerVisibleChanged(bool value)
    {
        if (_syncingPanelVisibility || _dockFactory == null)
            return;

        EnsureTool(ExplorerTool, "ExplorerToolDock", value);
    }

    partial void OnIsTerminalVisibleChanged(bool value)
    {
        if (!_suppressViewStatus)
            SetTransientStatus(value ? "Terminal shown" : "Terminal hidden");

        if (!_syncingPanelVisibility && _dockFactory != null)
            EnsureTool(TerminalTool, "TerminalToolDock", value);

        if (!value)
            return;

        var panel = TerminalTool.Panel;
        panel.SetWorkingDirectoryHint(SelectedTab?.FilePath);
        panel.EnsureStarted();
    }

    partial void OnIsDebugVisibleChanged(bool value)
    {
        Services.Ai.AiDebugLog.Shared.Enabled = value || _settingsService.Current.AiDebugMode;
        if (!_suppressViewStatus)
            SetTransientStatus(value ? "AI Debug shown" : "AI Debug hidden");

        if (!_syncingPanelVisibility && _dockFactory != null)
            EnsureTool(DebugTool, "TerminalToolDock", value);
    }

    partial void OnIsProblemsVisibleChanged(bool value)
    {
        if (!_suppressViewStatus)
            SetTransientStatus(value ? "Problems shown" : "Problems hidden");

        if (!_syncingPanelVisibility && _dockFactory != null)
            EnsureTool(ProblemsTool, "TerminalToolDock", value);
    }

    partial void OnThemeChanged(string value)
    {
        NotifyThemeProperties();
    }

    partial void OnSelectedTabChanged(DocumentViewModel? value)
    {
        HookSelectedTabSplit(value);
        _selectedTabDiagnostics = [];

        if (value != null)
            _ = CheckExternalChangeAsync(value);

        NotifySplitProperties();

        if (IsTerminalVisible)
            TerminalTool.Panel.SetWorkingDirectoryHint(value?.FilePath);

        if (_dockFactory != null && value != null)
        {
            var container = _dockFactory.GetContainerFromItem(value);
            if (container != null)
                _dockFactory.SetActiveDockable(container);
        }

        ScheduleStartupUpdateCheck();
    }

    private void HookSelectedTabSplit(DocumentViewModel? tab)
    {
        if (_splitHookTab != null && _splitHookHandler != null)
            _splitHookTab.PropertyChanged -= _splitHookHandler;
        if (_splitHookSplit != null && _splitHookSplitHandler != null)
            _splitHookSplit.PropertyChanged -= _splitHookSplitHandler;

        _splitHookTab = tab;
        _splitHookSplit = null;
        _splitHookSplitHandler = null;
        if (tab == null)
        {
            _splitHookHandler = null;
            return;
        }

        _splitHookHandler = (_, args) =>
        {
            if (args.PropertyName is nameof(DocumentViewModel.IsSplit) or nameof(DocumentViewModel.SplitVertical))
                NotifySplitProperties();
        };
        tab.PropertyChanged += _splitHookHandler;

        _splitHookSplit = tab.Split;
        _splitHookSplitHandler = (_, args) =>
        {
            if (args.PropertyName is nameof(SplitDocumentViewModel.SyncScroll)
                or nameof(SplitDocumentViewModel.SyncCursor)
                or nameof(SplitDocumentViewModel.Orientation))
                NotifySplitProperties();
        };
        tab.Split.PropertyChanged += _splitHookSplitHandler;
    }

    private void NotifySplitProperties()
    {
        OnPropertyChanged(nameof(IsSplitVerticalActive));
        OnPropertyChanged(nameof(IsSplitHorizontalActive));
        OnPropertyChanged(nameof(IsSplitSyncScrollActive));
        OnPropertyChanged(nameof(IsSplitSyncCursorActive));
    }

    private void NotifyThemeProperties()
    {
        OnPropertyChanged(nameof(IsThemeDark));
        OnPropertyChanged(nameof(IsThemeLight));
        OnPropertyChanged(nameof(IsThemeSystem));
        OnPropertyChanged(nameof(IsThemeMonokai));
        OnPropertyChanged(nameof(IsThemeHacker));
        OnPropertyChanged(nameof(IsThemeAmoled));
        OnPropertyChanged(nameof(IsThemeGithub));
        foreach (var item in CustomThemes)
            item.IsActive = string.Equals(Theme, ThemeIds.ToCustomSetting(item.Id), StringComparison.OrdinalIgnoreCase);
    }

    private void ApplyTheme(string theme)
    {
        if (string.Equals(Theme, theme, StringComparison.OrdinalIgnoreCase))
        {
            _settingsService.Update(s => s.Theme = theme);
            EditorThemeService.ApplyAppTheme(theme);
            PersistResolvedTheme();
            SetTransientStatus($"Theme: {ThemeDisplayName(Theme)}");
            NotifyThemeProperties();
            return;
        }

        Theme = theme;
        _settingsService.Update(s => s.Theme = theme);
        EditorThemeService.ApplyAppTheme(theme);
        PersistResolvedTheme();
        SetTransientStatus($"Theme: {ThemeDisplayName(Theme)}");
    }

    internal void RefreshCustomThemes()
    {
        CustomThemes.Clear();
        foreach (var info in EditorThemeService.Store.List())
        {
            CustomThemes.Add(new CustomThemeMenuItem
            {
                Id = info.Id,
                Name = info.Name,
                IsActive = string.Equals(Theme, ThemeIds.ToCustomSetting(info.Id), StringComparison.OrdinalIgnoreCase)
            });
        }

        OnPropertyChanged(nameof(HasCustomThemes));
    }

    private void OnCustomThemeLibraryChanged(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            RefreshCustomThemes();
            if (!ThemeIds.TryGetCustomId(Theme, out _))
                return;

            // Deleted or replaced library files: re-apply so a missing custom
            // theme falls back to Dark instead of leaving a dangling Custom:<id>.
            EditorThemeService.ApplyAppTheme(Theme);
            PersistResolvedTheme();
        });
    }

    private void PersistResolvedTheme()
    {
        var applied = EditorThemeService.CurrentAppTheme;
        if (string.Equals(Theme, applied, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(_settingsService.Current.Theme, applied, StringComparison.OrdinalIgnoreCase))
            return;

        Theme = applied;
        _settingsService.Update(s => s.Theme = applied);
        NotifyThemeProperties();
    }

    private string ThemeDisplayName(string theme)
    {
        if (ThemeIds.TryGetCustomId(theme, out var id))
        {
            var match = CustomThemes.FirstOrDefault(t =>
                string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));
            if (match != null)
                return match.Name;
        }

        return theme;
    }

    public void CheckSelectedTabForExternalChanges()
    {
        if (SelectedTab != null)
            _ = CheckExternalChangeAsync(SelectedTab);
    }

    public void OpenFilesFromExternal(string[] paths)
    {
        Dispatcher.UIThread.Post(() =>
        {
            BringMainWindowToFront();
            foreach (var path in CliArgs.ResolveFilePaths(paths))
                _ = OpenFileFromPath(path);
        });
    }

    private void BringMainWindowToFront()
    {
        TrayService.ShowMainWindow();
        var window = GetHostWindow();
        if (window == null)
            return;

        window.Topmost = true;
        window.Topmost = AlwaysOnTop;
    }

    private async Task CheckExternalChangeAsync(DocumentViewModel tab)
    {
        if (string.IsNullOrWhiteSpace(tab.FilePath) || tab.LastWriteTimeUtc == null)
            return;

        if (Interlocked.CompareExchange(ref _externalChangeGate, 1, 0) != 0)
        {
            _deferredExternalCheckPaths.Add(tab.FilePath);
            return;
        }

        try
        {
            await CheckExternalChangeCoreAsync(tab);
        }
        finally
        {
            Interlocked.Exchange(ref _externalChangeGate, 0);
            await DrainDeferredExternalChecksAsync();
        }
    }

    private async Task DrainDeferredExternalChecksAsync()
    {
        while (_deferredExternalCheckPaths.Count > 0)
        {
            var path = _deferredExternalCheckPaths.First();
            _deferredExternalCheckPaths.Remove(path);
            var tab = Tabs.FirstOrDefault(t =>
                t.FilePath != null &&
                string.Equals(t.FilePath, path, StringComparison.OrdinalIgnoreCase));
            if (tab == null)
                continue;

            if (Interlocked.CompareExchange(ref _externalChangeGate, 1, 0) != 0)
            {
                _deferredExternalCheckPaths.Add(path);
                return;
            }

            try
            {
                await CheckExternalChangeCoreAsync(tab);
            }
            finally
            {
                Interlocked.Exchange(ref _externalChangeGate, 0);
            }
        }
    }

    private async Task CheckExternalChangeCoreAsync(DocumentViewModel tab)
    {
        var path = tab.FilePath;
        if (string.IsNullOrWhiteSpace(path) || tab.LastWriteTimeUtc == null)
            return;

        DateTime current;
        bool exists;
        try
        {
            (exists, current) = await Task.Run(() =>
            {
                if (!File.Exists(path))
                    return (false, DateTime.MinValue);
                return (true, File.GetLastWriteTimeUtc(path));
            });
        }
        catch
        {
            return;
        }

        if (!exists)
        {
            if (_acknowledgedMissingPaths.Add(path))
                StatusText = $"Missing on disk: {Path.GetFileName(path)}";
            return;
        }

        _acknowledgedMissingPaths.Remove(path);

        if (current <= tab.LastWriteTimeUtc.Value.AddMilliseconds(50))
            return;

        Models.FileSnapshot snapshot;
        try
        {
            snapshot = await _fileService.ReadFileAsync(path);
        }
        catch
        {
            return;
        }

        var textIdentical = string.Equals(tab.Text, snapshot.Text, StringComparison.Ordinal);
        var action = ExternalChangePolicy.Decide(
            _settingsService.Current.AutoReloadExternalChanges,
            tab.IsDirty,
            textIdentical);

        switch (action)
        {
            case ExternalChangeAction.IgnoreIdentical:
                tab.LastWriteTimeUtc = snapshot.LastWriteTimeUtc;
                return;

            case ExternalChangeAction.Reload:
                ApplyExternalReload(tab, snapshot, $"Updated {Path.GetFileName(path)} from disk");
                return;

            case ExternalChangeAction.Prompt:
                await PromptExternalReloadAsync(tab, snapshot);
                return;
        }
    }

    private async Task PromptExternalReloadAsync(
        DocumentViewModel tab,
        FileSnapshot snapshot)
    {
        var owner = GetHostWindow();
        if (owner == null)
            return;

        var messageWindow = new Window
        {
            Title = "File Changed",
            Width = 420,
            Height = 160,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false,
            Content = BuildReloadPanel(tab, out var reload, out var keep)
        };

        var tcs = new TaskCompletionSource<bool>();
        reload.Click += (_, _) => { tcs.TrySetResult(true); messageWindow.Close(); };
        keep.Click += (_, _) => { tcs.TrySetResult(false); messageWindow.Close(); };
        messageWindow.Closed += (_, _) => tcs.TrySetResult(false);

        var dialogTask = messageWindow.ShowDialog(owner);
        var shouldReload = await tcs.Task;
        await dialogTask;
        if (!shouldReload)
        {
            tab.LastWriteTimeUtc = snapshot.LastWriteTimeUtc;
            return;
        }

        ApplyExternalReload(tab, snapshot, $"Reloaded {Path.GetFileName(tab.FilePath)}");
    }

    private void ApplyExternalReload(
        DocumentViewModel tab,
        FileSnapshot snapshot,
        string status)
    {
        var editor = GetHostWindow()?.FindDocumentEditor(tab) ?? GetSelectedEditor();
        var viewState = editor?.CaptureViewState();
        tab.ApplySnapshot(snapshot, tab.FilePath!, _settingsService.Current.InsertSpaces);
        editor?.RefreshEditorOptions();
        if (viewState != null)
            editor?.RestoreViewState(viewState);
        StatusText = status;
    }

    private static StackPanel BuildReloadPanel(DocumentViewModel tab, out Button reload, out Button keep)
    {
        reload = new Button { Content = "Reload", Width = 90, IsDefault = true };
        keep = new Button { Content = "Keep Mine", Width = 100, IsCancel = true };
        return new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 12,
            Children =
            {
                new TextBlock
                {
                    Text = $"\"{Path.GetFileName(tab.FilePath)}\" was modified externally. Reload?",
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                },
                new StackPanel
                {
                    Orientation = Avalonia.Layout.Orientation.Horizontal,
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
                    Spacing = 8,
                    Children = { reload, keep }
                }
            }
        };
    }

    private DocumentEditor? GetSelectedEditor()
    {
        return GetHostWindow()?.FindSelectedDocumentEditor();
    }

    private MainWindow? GetHostWindow()
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
            return null;

        return desktop.Windows.OfType<MainWindow>()
                   .FirstOrDefault(w => ReferenceEquals(w.DataContext, this))
               ?? desktop.MainWindow as MainWindow;
    }

    private static bool IsLastMainWindow()
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
            return true;

        return desktop.Windows.OfType<MainWindow>().Count() <= 1;
    }

    private void SaveSession(bool immediate = false)
    {
        if (_restoringSession && !immediate)
            return;

        SyncFileWatchers();
        var state = CaptureSessionState();
        if (immediate)
        {
            _sessionSaveTimer.Stop();
            _pendingSession = null;
            _sessionService.SaveSession(state);
            return;
        }

        _pendingSession = state;
        _sessionSaveTimer.Stop();
        _sessionSaveTimer.Start();
    }

    private void FlushSaveSession(bool background)
    {
        _sessionSaveTimer.Stop();
        var state = _pendingSession ?? CaptureSessionState();
        _pendingSession = null;
        if (background)
        {
            var service = _sessionService;
            _ = Task.Run(() => service.SaveSession(state));
            return;
        }

        _sessionService.SaveSession(state);
    }

    private SessionState CaptureSessionState() =>
        new()
        {
            SelectedPath = SelectedTab?.FilePath,
            SelectedIndex = SelectedTab == null ? -1 : Tabs.IndexOf(SelectedTab),
            Tabs = Tabs.Select(CaptureSessionTab).ToList(),
            WorkspaceRoot = _workspace.Root
        };

    private static SessionTabState CaptureSessionTab(DocumentViewModel tab)
    {
        var untitled = string.IsNullOrWhiteSpace(tab.FilePath);
        var needsText = untitled || tab.IsDirty;
        return new SessionTabState
        {
            Path = tab.FilePath ?? "",
            Title = tab.BaseTitle,
            Text = needsText ? tab.Text : null,
            IsDirty = tab.IsDirty || untitled,
            EncodingName = tab.Encoding,
            HasBom = tab.HasBom,
            LineEnding = tab.LineEnding,
            InsertSpaces = tab.InsertSpaces,
            LanguageOverrideExtension = tab.LanguageOverrideExtension,
            Line = Math.Max(1, tab.LineNumber),
            Column = Math.Max(1, tab.ColumnNumber),
            IsPinned = tab.IsPinned,
            IsSplit = tab.IsSplit,
            SplitVertical = tab.SplitVertical,
            SyncScroll = tab.Split.SyncScroll,
            SyncCursor = tab.Split.SyncCursor
        };
    }

    private static void ApplySplitState(DocumentViewModel tab, SessionTabState entry)
    {
        tab.Split.SyncScroll = entry.SyncScroll;
        tab.Split.SyncCursor = entry.SyncCursor;
        tab.Split.SplitVertical = entry.SplitVertical;
        tab.Split.IsSplit = entry.IsSplit;
    }

    private void ScheduleSessionRestore()
    {
        SetStatusBaseline("Restoring session…");
        var generation = ++_sessionRestoreGeneration;
        Dispatcher.UIThread.Post(() => _ = RestoreSessionAsync(generation), DispatcherPriority.Background);
    }

    private async Task RestoreSessionAsync(int generation, SessionState? preloaded = null)
    {
        _restoringSession = true;
        try
        {
            SessionState state;
            if (preloaded != null)
            {
                state = preloaded;
            }
            else
            {
                try
                {
                    state = await Task.Run(() => _sessionService.LoadSession());
                }
                catch
                {
                    state = new SessionState();
                }
            }

            if (generation != _sessionRestoreGeneration)
                return;

            DocumentViewModel? placeholder = null;
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                placeholder = Tabs.FirstOrDefault(IsUntouchedPlaceholder);
            });

            DocumentViewModel? selected = null;
            var snapshotIndex = 0;

            foreach (var entry in state.Tabs)
            {
                if (generation != _sessionRestoreGeneration)
                    return;

                DocumentViewModel? tab;
                try
                {
                    tab = await RestoreSessionTabAsync(entry);
                }
                catch
                {
                    snapshotIndex++;
                    continue;
                }

                if (generation != _sessionRestoreGeneration)
                    return;

                if (tab == null)
                {
                    snapshotIndex++;
                    continue;
                }

                var captureIndex = snapshotIndex;
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (generation != _sessionRestoreGeneration)
                        return;

                    Tabs.Add(tab);

                    if (state.SelectedIndex >= 0 && state.SelectedIndex == captureIndex)
                        selected = tab;
                    else if (state.SelectedIndex < 0 &&
                             state.SelectedPath != null &&
                             !string.IsNullOrWhiteSpace(entry.Path) &&
                             string.Equals(state.SelectedPath, entry.Path, StringComparison.OrdinalIgnoreCase))
                        selected = tab;
                });

                snapshotIndex++;
            }

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (generation != _sessionRestoreGeneration)
                    return;

                if (placeholder != null &&
                    Tabs.Contains(placeholder) &&
                    IsUntouchedPlaceholder(placeholder) &&
                    Tabs.Any(t => !ReferenceEquals(t, placeholder)))
                {
                    Tabs.Remove(placeholder);
                }

                BringPinnedTabsToFront();

                if (Tabs.Count > 0)
                    SelectedTab = selected ?? Tabs[0];
                else
                    NewTab();

                SyncFileWatchers();
                SetStatusBaseline(_workspace.Root == null
                    ? "Ready"
                    : $"Folder: {Path.GetFileName(_workspace.Root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))}");
            });
        }
        finally
        {
            if (generation == _sessionRestoreGeneration)
                _restoringSession = false;
        }
    }

    private static bool IsUntouchedPlaceholder(DocumentViewModel tab) =>
        string.IsNullOrWhiteSpace(tab.FilePath) &&
        !tab.IsDirty &&
        string.IsNullOrEmpty(tab.Text);

    private int PinnedCount() => Tabs.Count(t => t.IsPinned);

    private void InsertTabOrdered(DocumentViewModel tab)
    {
        if (tab.IsPinned)
            Tabs.Insert(PinnedCount(), tab);
        else
            Tabs.Add(tab);
    }

    private void BringPinnedTabsToFront()
    {
        var pinned = Tabs.Where(t => t.IsPinned).ToList();
        var unpinned = Tabs.Where(t => !t.IsPinned).ToList();
        if (pinned.Count == 0 || unpinned.Count == 0)
            return;
        // Already ordered.
        if (Tabs.Take(pinned.Count).All(t => t.IsPinned))
            return;
        Tabs.Clear();
        foreach (var t in pinned)
            Tabs.Add(t);
        foreach (var t in unpinned)
            Tabs.Add(t);
    }

    private async Task<DocumentViewModel?> RestoreSessionTabAsync(SessionTabState entry)
    {
        var hasPath = !string.IsNullOrWhiteSpace(entry.Path);
        if (hasPath && entry.Text == null)
        {
            var path = entry.Path!;
            var snapshot = await Task.Run(() =>
            {
                try
                {
                    if (!File.Exists(path))
                        return null;
                    return _fileService.ReadFile(path);
                }
                catch
                {
                    return null;
                }
            });

            if (snapshot == null)
                return null;

            var diskTab = new DocumentViewModel
            {
                WordWrap = WordWrap,
                FontSize = _settingsService.Current.FontSize,
                FontFamily = _settingsService.Current.FontFamily,
                LanguageOverrideExtension = entry.LanguageOverrideExtension,
                PendingRestoreLine = Math.Max(1, entry.Line),
                PendingRestoreColumn = Math.Max(1, entry.Column)
            };
            diskTab.ApplySnapshot(snapshot, path, _settingsService.Current.InsertSpaces);
            diskTab.IsPinned = entry.IsPinned;
            ApplySplitState(diskTab, entry);
            return diskTab;
        }

        return RestoreSessionTab(entry);
    }

    private DocumentViewModel? RestoreSessionTab(SessionTabState entry)
    {
        var hasPath = !string.IsNullOrWhiteSpace(entry.Path);
        var restoreFromText = entry.Text != null || !hasPath;

        if (hasPath && entry.Text == null)
        {
            if (!File.Exists(entry.Path))
                return null;

            var snapshot = _fileService.ReadFile(entry.Path);
            var diskTab = new DocumentViewModel
            {
                WordWrap = WordWrap,
                FontSize = _settingsService.Current.FontSize,
                FontFamily = _settingsService.Current.FontFamily,
                LanguageOverrideExtension = entry.LanguageOverrideExtension,
                PendingRestoreLine = Math.Max(1, entry.Line),
                PendingRestoreColumn = Math.Max(1, entry.Column)
            };
            diskTab.ApplySnapshot(snapshot, entry.Path, _settingsService.Current.InsertSpaces);
            diskTab.IsPinned = entry.IsPinned;
            ApplySplitState(diskTab, entry);
            return diskTab;
        }

        if (!restoreFromText)
            return null;

        var lineEnding = (entry.LineEnding ?? "LF").ToUpperInvariant() switch
        {
            "CRLF" => LineEndingKind.Crlf,
            "CR" => LineEndingKind.Cr,
            _ => LineEndingKind.Lf
        };

        Encoding encoding = FileService.CreateUtf8(false);
        var encodingName = string.IsNullOrWhiteSpace(entry.EncodingName) ? "UTF-8" : entry.EncodingName;
        if (encodingName.Contains("UTF-16 BE", StringComparison.OrdinalIgnoreCase))
            encoding = new UnicodeEncoding(true, true);
        else if (encodingName.Contains("UTF-16", StringComparison.OrdinalIgnoreCase))
            encoding = new UnicodeEncoding(false, true);
        else if (encodingName.Contains("LATIN", StringComparison.OrdinalIgnoreCase) ||
                 encodingName.Contains("ISO-8859", StringComparison.OrdinalIgnoreCase))
            encoding = Encoding.Latin1;

        var title = entry.Title;
        if (!hasPath)
        {
            if (TryParseUntitledNumber(title, out var untitledNumber))
            {
                _untitledCount = Math.Max(_untitledCount, untitledNumber);
            }
            else if (string.IsNullOrWhiteSpace(title) ||
                     title.StartsWith("Untitled", StringComparison.Ordinal))
            {
                _untitledCount++;
                title = $"Untitled {_untitledCount}";
            }
        }
        else
        {
            title = string.IsNullOrWhiteSpace(title) ? Path.GetFileName(entry.Path) : title;
        }

        var tab = new DocumentViewModel
        {
            WordWrap = WordWrap,
            FontSize = _settingsService.Current.FontSize,
            FontFamily = _settingsService.Current.FontFamily,
            LanguageOverrideExtension = entry.LanguageOverrideExtension,
            PendingRestoreLine = Math.Max(1, entry.Line),
            PendingRestoreColumn = Math.Max(1, entry.Column)
        };

        tab.RestoreClosedBuffer(
            hasPath ? entry.Path : null,
            title ?? "Untitled",
            entry.Text ?? "",
            entry.IsDirty || !hasPath,
            lineEnding,
            encoding,
            entry.HasBom,
            encodingName,
            entry.InsertSpaces);
        tab.IsPinned = entry.IsPinned;
        ApplySplitState(tab, entry);

        return tab;
    }

    private static bool TryParseUntitledNumber(string? title, out int number)
    {
        number = 0;
        if (string.IsNullOrWhiteSpace(title) ||
            !title.StartsWith("Untitled ", StringComparison.Ordinal))
            return false;

        return int.TryParse(title.AsSpan("Untitled ".Length), out number) && number > 0;
    }

    private void SyncFileWatchers() =>
        _fileWatcher.Sync(Tabs.Select(t => t.FilePath));

    private void OnWatchedFileChanged(object? sender, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        Dispatcher.UIThread.Post(() =>
        {
            _pendingWatcherPaths.Add(path);
            _watcherDebounceTimer.Stop();
            _watcherDebounceTimer.Start();
        });
    }

    private void FlushPendingWatcherChecks()
    {
        _watcherDebounceTimer.Stop();
        if (_pendingWatcherPaths.Count == 0)
            return;

        var paths = _pendingWatcherPaths.ToArray();
        _pendingWatcherPaths.Clear();

        foreach (var path in paths)
        {
            var tab = Tabs.FirstOrDefault(t =>
                t.FilePath != null &&
                string.Equals(t.FilePath, path, StringComparison.OrdinalIgnoreCase));
            if (tab != null)
                _ = CheckExternalChangeAsync(tab);
        }
    }

    private void PersistRecoverySnapshots()
    {
        try
        {
            var dirtyTabs = Tabs
                .Where(t => t.IsDirty || (string.IsNullOrWhiteSpace(t.FilePath) && !string.IsNullOrEmpty(t.Text)))
                .ToList();
            var activeIds = new HashSet<string>(StringComparer.Ordinal);

            foreach (var tab in dirtyTabs)
            {
                activeIds.Add(tab.RecoveryId);
                if (_recoverySavedVersions.TryGetValue(tab.RecoveryId, out var saved) &&
                    saved == tab.LspVersion)
                    continue;

                _recoveryService.SaveEntry(new RecoveryEntry
                {
                    Id = tab.RecoveryId,
                    FilePath = tab.FilePath,
                    Title = tab.BaseTitle,
                    Text = tab.Text,
                    WasDirty = tab.IsDirty || string.IsNullOrWhiteSpace(tab.FilePath),
                    EncodingName = tab.Encoding,
                    HasBom = tab.HasBom,
                    LineEnding = tab.LineEnding,
                    InsertSpaces = tab.InsertSpaces,
                    LanguageOverrideExtension = tab.LanguageOverrideExtension,
                    Line = Math.Max(1, tab.LineNumber),
                    Column = Math.Max(1, tab.ColumnNumber),
                    IsPinned = tab.IsPinned
                });
                _recoverySavedVersions[tab.RecoveryId] = tab.LspVersion;
            }

            foreach (var staleId in _recoverySavedVersions.Keys.Where(id => !activeIds.Contains(id)).ToList())
            {
                _recoveryService.DeleteEntry(staleId);
                _recoverySavedVersions.Remove(staleId);
            }

            if (dirtyTabs.Count == 0)
            {
                _recoveryService.ClearAll();
                _recoverySavedVersions.Clear();
            }
        }
        catch
        {
            // Recovery must never break editing.
        }
    }

    private void ScheduleRecoveryPrompt()
    {
        if (_recoveryPromptScheduled || !_recoveryService.HasPendingRecovery())
            return;

        _recoveryPromptScheduled = true;
        Dispatcher.UIThread.Post(async () => await OfferRecoveryAsync(), DispatcherPriority.Background);
    }

    private async Task OfferRecoveryAsync()
    {
        var entries = _recoveryService.ListEntries();
        if (entries.Count == 0)
            return;

        var owner = GetHostWindow();
        if (owner == null)
            return;

        var prompt = new Window
        {
            Title = "Recover Unsaved Buffers",
            Width = 460,
            Height = 180,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false
        };
        var restore = new Button { Content = "Restore", Width = 90, IsDefault = true };
        var discard = new Button { Content = "Discard", Width = 90, IsCancel = true };
        var tcs = new TaskCompletionSource<bool>();
        restore.Click += (_, _) => { tcs.TrySetResult(true); prompt.Close(); };
        discard.Click += (_, _) => { tcs.TrySetResult(false); prompt.Close(); };
        prompt.Closed += (_, _) => tcs.TrySetResult(false);
        prompt.Content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 12,
            Children =
            {
                new TextBlock
                {
                    Text = $"Recover {entries.Count} unsaved buffer(s) from the previous session?",
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                },
                new StackPanel
                {
                    Orientation = Avalonia.Layout.Orientation.Horizontal,
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
                    Spacing = 8,
                    Children = { discard, restore }
                }
            }
        };
        _ = prompt.ShowDialog(owner);
        if (!await tcs.Task)
        {
            _recoveryService.ClearAll();
            return;
        }

        foreach (var entry in entries)
            RestoreRecoveryEntry(entry);

        _recoveryService.ClearAll();
        StatusText = $"Restored {entries.Count} buffer(s)";
    }

    private void RestoreRecoveryEntry(RecoveryEntry entry)
    {
        var lineEnding = entry.LineEnding.ToUpperInvariant() switch
        {
            "CRLF" => LineEndingKind.Crlf,
            "CR" => LineEndingKind.Cr,
            _ => LineEndingKind.Lf
        };

        Encoding encoding = FileService.CreateUtf8(false);
        var hasBom = entry.HasBom;
        if (entry.EncodingName.Contains("UTF-16 BE", StringComparison.OrdinalIgnoreCase))
            encoding = new UnicodeEncoding(true, true);
        else if (entry.EncodingName.Contains("UTF-16", StringComparison.OrdinalIgnoreCase))
            encoding = new UnicodeEncoding(false, true);
        else if (entry.EncodingName.Contains("LATIN", StringComparison.OrdinalIgnoreCase) ||
                 entry.EncodingName.Contains("ISO-8859", StringComparison.OrdinalIgnoreCase))
            encoding = Encoding.Latin1;

        var tab = new DocumentViewModel
        {
            WordWrap = WordWrap,
            FontSize = _settingsService.Current.FontSize,
            FontFamily = _settingsService.Current.FontFamily,
            RecoveryId = string.IsNullOrWhiteSpace(entry.Id) ? Guid.NewGuid().ToString("N") : entry.Id,
            LanguageOverrideExtension = entry.LanguageOverrideExtension,
            PendingRestoreLine = Math.Max(1, entry.Line),
            PendingRestoreColumn = Math.Max(1, entry.Column)
        };

        tab.RestoreClosedBuffer(
            entry.FilePath,
            entry.Title,
            entry.Text,
            entry.WasDirty,
            lineEnding,
            encoding,
            hasBom,
            string.IsNullOrWhiteSpace(entry.EncodingName) ? "UTF-8" : entry.EncodingName,
            entry.InsertSpaces);
        tab.IsPinned = entry.IsPinned;

        InsertTabOrdered(tab);
        SelectedTab = tab;
        SyncFileWatchers();
    }

    public void AttachDock(DockControl dockControl)
    {
        _dockControl = dockControl;
        _dockFactory = dockControl.Factory;
        if (_dockFactory == null)
            return;

        ExplorerTool.FileTree = FileTree;
        _dockFactory.HideToolsOnClose = true;
        if (_dockFactory.ContextLocator != null)
        {
            _dockFactory.ContextLocator["Explorer"] = () => ExplorerTool;
            _dockFactory.ContextLocator["Terminal"] = () => TerminalTool;
            _dockFactory.ContextLocator["AiDebug"] = () => DebugTool;
            _dockFactory.ContextLocator["Problems"] = () => ProblemsTool;
        }

        ProblemsTool.Problems.NavigateRequested -= OnProblemNavigateRequested;
        ProblemsTool.Problems.NavigateRequested += OnProblemNavigateRequested;

        _dockFactory.DockableClosing += OnDockableClosing;
        _dockFactory.DockableClosed += OnDockableClosed;
        _dockFactory.ActiveDockableChanged += OnActiveDockableChanged;

        TryApplySavedLayout(dockControl);
        EnsureToolsRegistered();
        BindDocumentDockItemsSource();
        ApplyPanelVisibilityFromState();
        EnsureDocumentsBound();
        WireDocumentDockCreate();
        ApplyAiDebugModeFromSettings();
    }

    private void OnProblemNavigateRequested(ProblemEntry entry) =>
        _ = NavigateToProblemAsync(entry);

    private void WireDocumentDockCreate()
    {
        if (_dockControl?.Layout is not IDockable root)
            return;

        foreach (var docDock in EnumerateDockables(root).OfType<DocumentDock>())
        {
            if (docDock.Id != "Documents")
                continue;

            docDock.CanCreateDocument = true;
            docDock.CreateDocument = NewTabCommand;
        }
    }

    public void SaveDockLayout()
    {
        if (_dockControl?.Layout is IDockable layout)
            _dockLayout.TrySave(layout);
    }

    private void TryApplySavedLayout(DockControl dockControl)
    {
        if (_dockLayout.TryLoadRoot() is not IRootDock loaded)
            return;

        try
        {
            DockLayoutSanitizer.StripItemsSourceDocuments(loaded);
            dockControl.Layout = loaded;
        }
        catch
        {
            _dockLayout.Delete();
        }
    }

    private void BindDocumentDockItemsSource()
    {
        // GetDockable only consults DockableLocator, which stays empty for the
        // XAML layout. Walk the live tree so the document dock is actually bound.
        EnsureDocumentsBound();
    }

    private EditorDocumentGenerator? _editorDocuments;

    private void EnsureDocumentsBound()
    {
        if (_dockControl?.Layout is not IDockable root)
            return;

        _editorDocuments ??= new EditorDocumentGenerator(_settingsService, _lspManager);
        foreach (var docDock in EnumerateDockables(root).OfType<DocumentDock>())
        {
            if (docDock.Id != "Documents")
                continue;

            var before = docDock.VisibleDockables?.Count ?? 0;
            var sameSource = ReferenceEquals(docDock.ItemsSource, Tabs);
            docDock.ItemContainerGenerator = _editorDocuments;
            if (!sameSource || (before == 0 && Tabs.Count > 0))
            {
                docDock.ItemsSource = null;
                docDock.ItemsSource = Tabs;
            }
        }
    }

    private void EnsureTool(Tool tool, string dockId, bool visible)
    {
        var dock = FindInLayout<IDock>(dockId);
        var visibleHere = dock?.VisibleDockables?.Contains(tool) == true;
        var hidden = _dockFactory?.FindRoot(tool, _ => true)?.HiddenDockables?.Contains(tool) == true;
        if (_dockFactory == null || dock == null)
            return;

        if (visible)
        {
            if (hidden)
                _dockFactory.RestoreDockable(tool);
            else if (!visibleHere)
                _dockFactory.AddDockable(dock, tool);
        }
        else if (visibleHere)
        {
            _dockFactory.HideDockable(tool);
        }
    }

    private void EnsureToolsRegistered()
    {
        if (_dockFactory == null)
            return;

        RegisterToolInDock("ExplorerToolDock", ExplorerTool);
        RegisterToolInDock("TerminalToolDock", TerminalTool);
        RegisterToolInDock("TerminalToolDock", DebugTool);
        RegisterToolInDock("TerminalToolDock", ProblemsTool);
    }

    private void RegisterToolInDock(string dockId, Tool tool)
    {
        var dock = FindInLayout<IDock>(dockId);
        if (dock == null)
            return;

        var existing = FindInLayout<IDockable>(tool.Id);
        if (existing != null && !ReferenceEquals(existing, tool))
            _dockFactory!.RemoveDockable(existing, collapse: false);

        if (dock.VisibleDockables?.Contains(tool) != true)
            _dockFactory!.AddDockable(dock, tool);
    }

    private T? FindInLayout<T>(string id) where T : class, IDockable
    {
        if (_dockControl?.Layout is not IDockable root || string.IsNullOrEmpty(id))
            return null;

        return EnumerateDockables(root).OfType<T>().FirstOrDefault(d => d.Id == id);
    }

    private static IEnumerable<IDockable> EnumerateDockables(IDockable node)
    {
        yield return node;
        if (node is not IDock dock || dock.VisibleDockables == null)
            yield break;

        foreach (var child in dock.VisibleDockables)
        {
            foreach (var nested in EnumerateDockables(child))
                yield return nested;
        }
    }

    private void ApplyPanelVisibilityFromState()
    {
        if (_dockFactory == null)
            return;

        _syncingPanelVisibility = true;
        try
        {
            EnsureTool(ExplorerTool, "ExplorerToolDock", IsExplorerVisible);
            EnsureTool(TerminalTool, "TerminalToolDock", IsTerminalVisible);
            EnsureTool(DebugTool, "TerminalToolDock", IsDebugVisible);
            EnsureTool(ProblemsTool, "TerminalToolDock", IsProblemsVisible);
        }
        finally
        {
            _syncingPanelVisibility = false;
        }
    }

    private void ApplyAiDebugModeFromSettings()
    {
        var enabled = _settingsService.Current.AiDebugMode;
        Services.Ai.AiDebugLog.Shared.Enabled = enabled || IsDebugVisible;
        if (enabled && !IsDebugVisible)
            IsDebugVisible = true;
        else if (!enabled && IsDebugVisible)
        {
            // Keep panel if user opened it manually; logging follows Enabled flag above.
        }
    }

    private void OnDockableClosing(object? sender, DockableClosingEventArgs e)
    {
        if (e.Dockable is not IDocument doc || doc.Context is not DocumentViewModel tab)
            return;

        e.Cancel = true;
        Dispatcher.UIThread.Post(() => _ = CloseTabCoreAsync(tab));
    }

    private void OnDockableClosed(object? sender, DockableClosedEventArgs e)
    {
        if (e.Dockable?.Id == ExplorerTool.Id)
        {
            _syncingPanelVisibility = true;
            try
            {
                IsExplorerVisible = false;
            }
            finally
            {
                _syncingPanelVisibility = false;
            }

            return;
        }

        if (e.Dockable?.Id == TerminalTool.Id)
        {
            _syncingPanelVisibility = true;
            try
            {
                IsTerminalVisible = false;
            }
            finally
            {
                _syncingPanelVisibility = false;
            }

            return;
        }

        if (e.Dockable?.Id == DebugTool.Id)
        {
            _syncingPanelVisibility = true;
            try
            {
                IsDebugVisible = false;
            }
            finally
            {
                _syncingPanelVisibility = false;
            }

            return;
        }

        if (e.Dockable?.Id == ProblemsTool.Id)
        {
            _syncingPanelVisibility = true;
            try
            {
                IsProblemsVisible = false;
            }
            finally
            {
                _syncingPanelVisibility = false;
            }
        }
    }

    private void OnActiveDockableChanged(object? sender, ActiveDockableChangedEventArgs e)
    {
        if (e.Dockable is IDocument doc && doc.Context is DocumentViewModel tab &&
            !ReferenceEquals(SelectedTab, tab))
        {
            SelectedTab = tab;
        }
    }

}
