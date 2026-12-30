using TextMateSharp.Grammars;
using x_pad.Services;

namespace x_pad.Tests;

[Collection("EditorThemeService")]
public class EditorThemeServiceTests : IDisposable
{
    public EditorThemeServiceTests()
    {
        EditorThemeService.SetTextMateTheme(ThemeName.DarkPlus, force: true);
    }

    public void Dispose()
    {
        EditorThemeService.SetTextMateTheme(ThemeName.DarkPlus, force: true);
    }

    [Fact]
    public void Defaults_are_dark_plus_surface()
    {
        Assert.Equal(ThemeName.DarkPlus, EditorThemeService.CurrentTextMateTheme);
        Assert.Equal("Dark", EditorThemeService.CurrentAppTheme);
        Assert.Equal("#1E1E1E", EditorThemeService.CurrentSurface.BackgroundHex);
        Assert.Equal("#D4D4D4", EditorThemeService.CurrentSurface.ForegroundHex);
        Assert.Null(EditorThemeService.CurrentCustomTheme);
        Assert.NotNull(EditorThemeService.Store);
    }

    [Fact]
    public void ApplyAppTheme_without_application_is_noop()
    {
        EditorThemeService.ApplyAppTheme("Light");
        Assert.Equal("Dark", EditorThemeService.CurrentAppTheme);
        Assert.Equal(ThemeName.DarkPlus, EditorThemeService.CurrentTextMateTheme);
    }

    [Fact]
    public void SetTextMateTheme_updates_current_and_raises_event()
    {
        EditorThemeChange? seen = null;
        void Handler(EditorThemeChange change) => seen = change;
        EditorThemeService.ThemeChanged += Handler;
        try
        {
            EditorThemeService.SetTextMateTheme(ThemeName.LightPlus, force: true);
            Assert.Equal(ThemeName.LightPlus, EditorThemeService.CurrentTextMateTheme);
            Assert.NotNull(seen);
            Assert.Equal(ThemeName.LightPlus, seen!.Value.TextMateTheme);
            Assert.Null(seen.Value.CustomRawTheme);
        }
        finally
        {
            EditorThemeService.ThemeChanged -= Handler;
        }
    }

    [Fact]
    public void SetTextMateTheme_same_theme_without_force_skips_event()
    {
        EditorThemeService.SetTextMateTheme(ThemeName.Monokai, force: true);
        var raised = 0;
        void Handler(EditorThemeChange _) => raised++;
        EditorThemeService.ThemeChanged += Handler;
        try
        {
            EditorThemeService.SetTextMateTheme(ThemeName.Monokai);
            Assert.Equal(0, raised);
            EditorThemeService.SetTextMateTheme(ThemeName.Monokai, force: true);
            Assert.Equal(1, raised);
        }
        finally
        {
            EditorThemeService.ThemeChanged -= Handler;
        }
    }

    [Fact]
    public void RefreshCurrentTheme_reapplies_built_in_theme()
    {
        EditorThemeService.SetTextMateTheme(ThemeName.Abbys, force: true);
        EditorThemeChange? seen = null;
        void Handler(EditorThemeChange change) => seen = change;
        EditorThemeService.ThemeChanged += Handler;
        try
        {
            EditorThemeService.RefreshCurrentTheme();
            Assert.NotNull(seen);
            Assert.Equal(ThemeName.Abbys, seen!.Value.TextMateTheme);
            Assert.Null(seen.Value.CustomRawTheme);
        }
        finally
        {
            EditorThemeService.ThemeChanged -= Handler;
        }
    }
}

[CollectionDefinition("EditorThemeService", DisableParallelization = true)]
public class EditorThemeServiceCollection;
