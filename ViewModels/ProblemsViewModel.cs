using System;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using x_pad.Services;
using x_pad.Services.Lsp;

namespace x_pad.ViewModels;

public sealed partial class ProblemsViewModel : ObservableObject
{
    private readonly ProblemsDiagnosticsStore _store = new();

    [ObservableProperty]
    private ProblemEntry? selectedProblem;

    /// <summary>0 = All, 1 = Errors, 2 = Errors+Warnings, 3 = through Info, 4 = through Hint.</summary>
    [ObservableProperty]
    private int severityFilterIndex;

    public ObservableCollection<ProblemEntry> Items { get; } = new();

    public event Action<ProblemEntry>? NavigateRequested;

    public int Count => Items.Count;

    public void SetDiagnostics(string uri, IReadOnlyList<LspDiagnostic> diagnostics)
    {
        _store.SetDiagnostics(uri, diagnostics);
        Rebuild();
    }

    public void ClearAll()
    {
        _store.Clear();
        Rebuild();
    }

    partial void OnSeverityFilterIndexChanged(int value) => Rebuild();

    [RelayCommand]
    private void ActivateSelected()
    {
        if (SelectedProblem != null)
            NavigateRequested?.Invoke(SelectedProblem);
    }

    [RelayCommand]
    private void ActivateItem(ProblemEntry? entry)
    {
        if (entry == null)
            return;
        SelectedProblem = entry;
        NavigateRequested?.Invoke(entry);
    }

    private void Rebuild()
    {
        var maxSeverity = SeverityFilterIndex switch
        {
            1 => 1,
            2 => 2,
            3 => 3,
            4 => 4,
            _ => (int?)null
        };

        var next = _store.BuildEntries(maxSeverity);
        Items.Clear();
        foreach (var item in next)
            Items.Add(item);

        OnPropertyChanged(nameof(Count));
    }
}
