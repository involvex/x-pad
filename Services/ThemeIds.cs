using System;

namespace x_pad.Services;

/// <summary>Settings values for imported themes use <c>Custom:&lt;id&gt;</c>.</summary>
public static class ThemeIds
{
    public const string CustomPrefix = "Custom:";
    public const string DefaultTheme = "Dark";

    public static readonly string[] BuiltInThemes =
        ["Dark", "Light", "System", "Monokai", "Hacker", "Amoled", "Github"];

    public static bool IsBuiltIn(string? theme)
    {
        if (string.IsNullOrWhiteSpace(theme))
            return false;

        foreach (var name in BuiltInThemes)
        {
            if (string.Equals(name, theme, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public static bool TryGetCustomId(string? theme, out string id)
    {
        id = "";
        if (string.IsNullOrWhiteSpace(theme))
            return false;
        if (!theme.StartsWith(CustomPrefix, StringComparison.OrdinalIgnoreCase))
            return false;

        id = theme[CustomPrefix.Length..].Trim();
        return id.Length > 0;
    }

    public static string ToCustomSetting(string id) => CustomPrefix + id;
}
