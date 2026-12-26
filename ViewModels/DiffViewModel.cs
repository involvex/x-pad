using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using x_pad.Services;

namespace x_pad.ViewModels;

public sealed class DiffRowViewModel
{
    private static readonly IBrush EqualBrush = Brushes.Transparent;
    private static readonly IBrush InsertBrush = new SolidColorBrush(Color.Parse("#4098C379"));
    private static readonly IBrush DeleteBrush = new SolidColorBrush(Color.Parse("#40E06C75"));
    private static readonly IBrush ChangeBrush = new SolidColorBrush(Color.Parse("#40E5C07B"));

    public DiffRowViewModel(DiffLine line)
    {
        Line = line;
        Background = line.Kind switch
        {
            DiffLineKind.Insert => InsertBrush,
            DiffLineKind.Delete => DeleteBrush,
            DiffLineKind.Change => ChangeBrush,
            _ => EqualBrush
        };
    }

    public DiffLine Line { get; }
    public IBrush Background { get; }
    public string LeftNumberDisplay => Line.LeftNumberDisplay;
    public string RightNumberDisplay => Line.RightNumberDisplay;
    public string LeftText => Line.LeftText;
    public string RightText => Line.RightText;
    public string KindGlyph => Line.KindGlyph;
    public bool IsChange => Line.IsChange;
}

public partial class DiffViewModel : ViewModelBase
{
    public DiffViewModel(string leftTitle, string rightTitle, DiffResult result)
    {
        LeftTitle = leftTitle;
        RightTitle = rightTitle;
        UnifiedText = result.UnifiedText;
        ChangeCount = result.ChangeCount;
        SummaryText = result.Identical
            ? "Files are identical"
            : $"{result.ChangeCount} changed line(s)";

        foreach (var line in result.Lines)
            Rows.Add(new DiffRowViewModel(line));

        RebuildChangeIndexes();
        if (_changeIndexes.Count > 0)
            SelectedIndex = _changeIndexes[0];
    }

    public string LeftTitle { get; }
    public string RightTitle { get; }
    public string UnifiedText { get; }
    public int ChangeCount { get; }
    public string SummaryText { get; }
    public ObservableCollection<DiffRowViewModel> Rows { get; } = [];

    private readonly System.Collections.Generic.List<int> _changeIndexes = [];

    [ObservableProperty]
    private bool isSideBySide = true;

    [ObservableProperty]
    private int selectedIndex = -1;

    public bool IsUnified => !IsSideBySide;

    partial void OnIsSideBySideChanged(bool value) => OnPropertyChanged(nameof(IsUnified));

    [RelayCommand]
    private void ShowSideBySide() => IsSideBySide = true;

    [RelayCommand]
    private void ShowUnified() => IsSideBySide = false;

    [RelayCommand]
    private void NextChange()
    {
        if (_changeIndexes.Count == 0)
            return;

        var next = _changeIndexes.FindIndex(i => i > SelectedIndex);
        SelectedIndex = next >= 0 ? _changeIndexes[next] : _changeIndexes[0];
    }

    [RelayCommand]
    private void PreviousChange()
    {
        if (_changeIndexes.Count == 0)
            return;

        for (var i = _changeIndexes.Count - 1; i >= 0; i--)
        {
            if (_changeIndexes[i] < SelectedIndex)
            {
                SelectedIndex = _changeIndexes[i];
                return;
            }
        }

        SelectedIndex = _changeIndexes[^1];
    }

    private void RebuildChangeIndexes()
    {
        _changeIndexes.Clear();
        for (var i = 0; i < Rows.Count; i++)
        {
            if (Rows[i].IsChange)
                _changeIndexes.Add(i);
        }
    }
}
