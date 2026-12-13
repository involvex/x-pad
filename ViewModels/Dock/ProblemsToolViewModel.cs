using System;
using Dock.Model.Avalonia.Controls;
using x_pad.Views;

namespace x_pad.ViewModels.Dock;

public sealed class ProblemsToolViewModel : Tool
{
    public ProblemsPanel Panel { get; } = new() { Name = "ProblemsHost" };

    public ProblemsViewModel Problems { get; } = new();

    public ProblemsToolViewModel()
    {
        Id = "Problems";
        Title = "Problems";
        CanClose = true;
        CanPin = true;
        CanFloat = true;
        Panel.DataContext = Problems;
        Content = new Func<IServiceProvider, object>(_ => Panel);
    }
}
