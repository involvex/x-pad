using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using x_pad.Services;
using x_pad.ViewModels;

namespace x_pad.Views;

public partial class DiffWindow : Window
{
    private bool _syncingScroll;
    private bool _syncingSelection;
    private ScrollViewer? _leftScroll;
    private ScrollViewer? _rightScroll;

    public DiffWindow()
    {
        InitializeComponent();
        ApplySurface();
        Opened += OnOpened;
        Closed += (_, _) => EditorThemeService.ThemeChanged -= OnThemeChanged;
        EditorThemeService.ThemeChanged += OnThemeChanged;
        KeyDown += OnWindowKeyDown;
    }

    public DiffWindow(DiffViewModel viewModel) : this()
    {
        DataContext = viewModel;
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(DiffViewModel.SelectedIndex))
                ScrollSelectedIntoView();
        };
    }

    private void OnThemeChanged(TextMateSharp.Grammars.ThemeName _) =>
        Dispatcher.UIThread.Post(ApplySurface);

    private void ApplySurface()
    {
        var surface = EditorThemeService.CurrentSurface;
        Background = Avalonia.Media.Brush.Parse(surface.BackgroundHex);
        Foreground = Avalonia.Media.Brush.Parse(surface.ForegroundHex);
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        var left = this.FindControl<ListBox>("LeftList");
        var right = this.FindControl<ListBox>("RightList");
        if (left == null || right == null)
            return;

        left.SelectionChanged += (_, _) => SyncSelection(left, right);
        right.SelectionChanged += (_, _) => SyncSelection(right, left);

        Dispatcher.UIThread.Post(() =>
        {
            _leftScroll = left.FindDescendantOfType<ScrollViewer>();
            _rightScroll = right.FindDescendantOfType<ScrollViewer>();
            if (_leftScroll != null)
                _leftScroll.ScrollChanged += (_, _) => SyncScroll(_leftScroll, _rightScroll);
            if (_rightScroll != null)
                _rightScroll.ScrollChanged += (_, _) => SyncScroll(_rightScroll, _leftScroll);
            left.Focus();
            ScrollSelectedIntoView();
        }, DispatcherPriority.Loaded);
    }

    private void SyncSelection(ListBox source, ListBox target)
    {
        if (_syncingSelection)
            return;
        _syncingSelection = true;
        target.SelectedIndex = source.SelectedIndex;
        _syncingSelection = false;
    }

    private void SyncScroll(ScrollViewer? source, ScrollViewer? target)
    {
        if (_syncingScroll || source == null || target == null)
            return;
        _syncingScroll = true;
        target.Offset = source.Offset;
        _syncingScroll = false;
    }

    private void ScrollSelectedIntoView()
    {
        if (DataContext is not DiffViewModel vm || vm.SelectedIndex < 0)
            return;

        var left = this.FindControl<ListBox>("LeftList");
        var right = this.FindControl<ListBox>("RightList");
        if (left == null || right == null)
            return;
        if (vm.SelectedIndex >= 0 && vm.SelectedIndex < vm.Rows.Count)
        {
            var row = vm.Rows[vm.SelectedIndex];
            left.ScrollIntoView(row);
            right.ScrollIntoView(row);
        }
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not DiffViewModel vm)
            return;

        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F8)
        {
            vm.NextChangeCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.F7)
        {
            vm.PreviousChangeCommand.Execute(null);
            e.Handled = true;
        }
    }
}
