using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.VisualTree;
using TextMateSharp.Grammars;
using TextMateSharp.Themes;

namespace x_pad.Services;

public readonly record struct EditorSurface(string BackgroundHex, string ForegroundHex);

/// <summary>
/// Theme-change payload. <see cref="CustomRawTheme"/> is set when an imported
/// TextMate / VS Code theme is active; otherwise editors load <see cref="TextMateTheme"/>.
/// </summary>
public readonly record struct EditorThemeChange(ThemeName TextMateTheme, IRawTheme? CustomRawTheme);

public static class EditorThemeService
{
    private static readonly CustomThemeStore ThemeStore = new();

    public static ThemeName CurrentTextMateTheme { get; private set; } = ThemeName.DarkPlus;

    public static string CurrentAppTheme { get; private set; } = "Dark";

    public static EditorSurface CurrentSurface { get; private set; } = new("#1E1E1E", "#D4D4D4");

    public static LoadedTheme? CurrentCustomTheme { get; private set; }

    public static CustomThemeStore Store => ThemeStore;

    public static event Action<EditorThemeChange>? ThemeChanged;

    public static void ApplyAppTheme(string theme)
    {
        if (Application.Current == null)
            return;

        var resolved = EditorThemeResolver.Resolve(theme, ThemeStore);
        if (resolved.FellBackToDark)
            LogThemeFallback(theme);

        CurrentAppTheme = resolved.SettingValue;
        ThemeVariant variant;
        if (resolved.IsCustom && resolved.CustomTheme != null)
        {
            CurrentCustomTheme = resolved.CustomTheme;
            variant = resolved.CustomTheme.IsDark ? ThemeVariant.Dark : ThemeVariant.Light;
            Application.Current.RequestedThemeVariant = variant;
            CurrentSurface = new(resolved.CustomTheme.BackgroundHex, resolved.CustomTheme.ForegroundHex);
            var fallback = resolved.CustomTheme.IsDark ? ThemeName.DarkPlus : ThemeName.LightPlus;
            SetEditorTheme(fallback, resolved.CustomTheme.RawTheme, force: true);
        }
        else
        {
            CurrentCustomTheme = null;
            switch (resolved.SettingValue)
            {
                case "Light":
                    variant = ThemeVariant.Light;
                    Application.Current.RequestedThemeVariant = variant;
                    CurrentSurface = new("#FFFFFF", "#1E1E1E");
                    SetTextMateTheme(ThemeName.LightPlus, force: true);
                    break;
                case "System":
                    variant = ThemeVariant.Default;
                    Application.Current.RequestedThemeVariant = variant;
                    var isDark = Application.Current.ActualThemeVariant == ThemeVariant.Dark;
                    CurrentSurface = isDark
                        ? new("#1E1E1E", "#D4D4D4")
                        : new("#FFFFFF", "#1E1E1E");
                    SetTextMateTheme(isDark ? ThemeName.DarkPlus : ThemeName.LightPlus, force: true);
                    break;
                case "Monokai":
                    variant = ThemeVariant.Dark;
                    Application.Current.RequestedThemeVariant = variant;
                    CurrentSurface = new("#272822", "#F8F8F2");
                    SetTextMateTheme(ThemeName.Monokai, force: true);
                    break;
                case "Hacker":
                    variant = ThemeVariant.Dark;
                    Application.Current.RequestedThemeVariant = variant;
                    CurrentSurface = new("#020b02", "#33ff66");
                    SetTextMateTheme(ThemeName.Abbys, force: true);
                    break;
                case "Amoled":
                    variant = ThemeVariant.Dark;
                    Application.Current.RequestedThemeVariant = variant;
                    CurrentSurface = new("#000000", "#E6E6E6");
                    SetTextMateTheme(ThemeName.HighContrastDark, force: true);
                    break;
                case "Github":
                    variant = ThemeVariant.Dark;
                    Application.Current.RequestedThemeVariant = variant;
                    CurrentSurface = new("#0D1117", "#E6EDF3");
                    SetTextMateTheme(ThemeName.DarkPlus, force: true);
                    break;
                default:
                    variant = ThemeVariant.Dark;
                    Application.Current.RequestedThemeVariant = variant;
                    CurrentSurface = new("#1E1E1E", "#D4D4D4");
                    SetTextMateTheme(ThemeName.DarkPlus, force: true);
                    break;
            }
        }

        PropagateChrome(variant);
    }

    public static void SetTextMateTheme(ThemeName theme, bool force = false)
    {
        SetEditorTheme(theme, customRawTheme: null, force);
    }

    /// <summary>Re-apply the current theme so late-created editors pick up TextMate colors.</summary>
    public static void RefreshCurrentTheme()
    {
        if (CurrentCustomTheme != null)
        {
            SetEditorTheme(CurrentTextMateTheme, CurrentCustomTheme.RawTheme, force: true);
            return;
        }

        SetTextMateTheme(CurrentTextMateTheme, force: true);
    }

    private static void SetEditorTheme(ThemeName theme, IRawTheme? customRawTheme, bool force)
    {
        if (!force && customRawTheme == null && CurrentCustomTheme == null && CurrentTextMateTheme == theme)
            return;

        CurrentTextMateTheme = theme;
        if (customRawTheme == null)
            CurrentCustomTheme = null;
        ThemeChanged?.Invoke(new EditorThemeChange(theme, customRawTheme ?? CurrentCustomTheme?.RawTheme));
    }

    private static void PropagateChrome(ThemeVariant variant)
    {
        // Keep open windows + named chrome scopes in sync (Win32 title bar / menus / tabs).
        if (Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop)
        {
            var scoped = variant == ThemeVariant.Default ? null : variant;
            foreach (var window in desktop.Windows)
            {
                window.RequestedThemeVariant = scoped;
                foreach (var scope in window.GetVisualDescendants().OfType<ThemeVariantScope>())
                {
                    if (scope.Name == "AppChromeScope")
                        scope.RequestedThemeVariant = scoped ?? ThemeVariant.Default;
                }
            }
        }
    }

    private static void LogThemeFallback(string? requested)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.DataDirectory);
            File.AppendAllText(
                AppPaths.CrashLogPath,
                $"{DateTime.Now:O} theme: falling back to Dark because '{requested}' is missing or invalid.{Environment.NewLine}");
        }
        catch
        {
            // Non-fatal: keep the editor usable even if logging fails.
        }
    }
}
