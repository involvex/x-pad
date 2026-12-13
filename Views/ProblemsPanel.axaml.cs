using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using x_pad.Services;
using x_pad.ViewModels;

namespace x_pad.Views;

public partial class ProblemsPanel : UserControl
{
    public ProblemsPanel()
    {
        InitializeComponent();
    }

    private ProblemsViewModel? Vm => DataContext as ProblemsViewModel;

    private void OnListDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is Control { DataContext: ProblemEntry entry })
            Vm?.ActivateItemCommand.Execute(entry);
        else
            Vm?.ActivateSelectedCommand.Execute(null);
    }

    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Return)
        {
            Vm?.ActivateSelectedCommand.Execute(null);
            e.Handled = true;
        }
    }
}
