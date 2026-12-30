using System;

namespace x_pad.Services;

public readonly record struct ResolvedEditorTheme(
    string SettingValue,
    bool IsCustom,
    LoadedTheme? CustomTheme,
    bool FellBackToDark);

/// <summary>
/// Pure theme-id resolution used at startup and when applying settings.
/// Corrupt or missing custom themes fall back to Dark.
/// </summary>
public static class EditorThemeResolver
{
    public static ResolvedEditorTheme Resolve(string? theme, CustomThemeStore store)
    {
        if (ThemeIds.IsBuiltIn(theme))
        {
            var canonical = CanonicalBuiltIn(theme!);
            return new ResolvedEditorTheme(canonical, false, null, false);
        }

        if (ThemeIds.TryGetCustomId(theme, out var id))
        {
            var loaded = store.TryLoad(id);
            if (loaded != null)
                return new ResolvedEditorTheme(ThemeIds.ToCustomSetting(id), true, loaded, false);

            return new ResolvedEditorTheme(ThemeIds.DefaultTheme, false, null, true);
        }

        return new ResolvedEditorTheme(ThemeIds.DefaultTheme, false, null, FellBackToDark: !string.IsNullOrWhiteSpace(theme) &&
            !string.Equals(theme, ThemeIds.DefaultTheme, StringComparison.OrdinalIgnoreCase));
    }

    private static string CanonicalBuiltIn(string theme)
    {
        foreach (var name in ThemeIds.BuiltInThemes)
        {
            if (string.Equals(name, theme, StringComparison.OrdinalIgnoreCase))
                return name;
        }

        return ThemeIds.DefaultTheme;
    }
}
