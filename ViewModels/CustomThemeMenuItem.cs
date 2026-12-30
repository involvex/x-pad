using CommunityToolkit.Mvvm.ComponentModel;

namespace x_pad.ViewModels;

public partial class CustomThemeMenuItem : ObservableObject
{
    public required string Id { get; init; }
    public required string Name { get; init; }

    [ObservableProperty]
    private bool isActive;
}
