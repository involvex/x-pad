using TextMateSharp.Themes;

namespace x_pad.Services;

public sealed class LoadedTheme
{
    public required string Name { get; init; }
    public required IRawTheme RawTheme { get; init; }
    public required string BackgroundHex { get; init; }
    public required string ForegroundHex { get; init; }
    public required bool IsDark { get; init; }
}
