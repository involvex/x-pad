using System.Text;
using TextMateSharp.Grammars;
using TextMateSharp.Themes;
using x_pad.Services;

namespace x_pad.Tests;

public class TextMateThemeLoaderTests
{
    private const string DarkTmTheme = """
        <?xml version="1.0" encoding="UTF-8"?>
        <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
        <plist version="1.0">
        <dict>
        	<key>name</key>
        	<string>Fixture Dark</string>
        	<key>settings</key>
        	<array>
        		<dict>
        			<key>settings</key>
        			<dict>
        				<key>background</key>
        				<string>#1E1E1E</string>
        				<key>foreground</key>
        				<string>#D4D4D4</string>
        			</dict>
        		</dict>
        		<dict>
        			<key>scope</key>
        			<string>comment</string>
        			<key>settings</key>
        			<dict>
        				<key>foreground</key>
        				<string>#6A9955</string>
        			</dict>
        		</dict>
        	</array>
        </dict>
        </plist>
        """;

    private const string LightTmTheme = """
        <?xml version="1.0" encoding="UTF-8"?>
        <plist version="1.0">
        <dict>
        	<key>settings</key>
        	<array>
        		<dict>
        			<key>settings</key>
        			<dict>
        				<key>background</key>
        				<string>#FFFFFF</string>
        				<key>foreground</key>
        				<string>#1E1E1E</string>
        			</dict>
        		</dict>
        	</array>
        </dict>
        </plist>
        """;

    private const string VsCodeJson = """
        {
          "name": "Fixture VSCode",
          "type": "dark",
          "colors": {
            "editor.background": "#282a36",
            "editor.foreground": "#f8f8f2"
          },
          "tokenColors": [
            {
              "scope": ["comment", "punctuation.definition.comment"],
              "settings": { "foreground": "#6272a4", "fontStyle": "italic" }
            },
            {
              "scope": "keyword",
              "settings": { "foreground": "#ff79c6" }
            }
          ]
        }
        """;

    [Fact]
    public void LoadText_tmTheme_reads_name_surface_and_dark()
    {
        var loaded = TextMateThemeLoader.LoadText(DarkTmTheme, "fallback");
        Assert.Equal("Fixture Dark", loaded.Name);
        Assert.Equal("#1E1E1E", loaded.BackgroundHex);
        Assert.Equal("#D4D4D4", loaded.ForegroundHex);
        Assert.True(loaded.IsDark);
        Assert.NotNull(loaded.RawTheme.GetSettings());
        Assert.True(loaded.RawTheme.GetSettings()!.Count >= 2);

        var parsed = Theme.CreateFromRawTheme(loaded.RawTheme, new RegistryOptions(ThemeName.DarkPlus));
        Assert.NotNull(parsed);
    }

    [Fact]
    public void LoadText_light_tmTheme_is_not_dark_and_falls_back_name()
    {
        var loaded = TextMateThemeLoader.LoadText(LightTmTheme, "paper-light");
        Assert.Equal("paper-light", loaded.Name);
        Assert.Equal("#FFFFFF", loaded.BackgroundHex);
        Assert.False(loaded.IsDark);
    }

    [Fact]
    public void LoadText_vscode_json_reads_gui_colors_and_token_scopes()
    {
        var loaded = TextMateThemeLoader.LoadText(VsCodeJson, "fallback");
        Assert.Equal("Fixture VSCode", loaded.Name);
        Assert.Equal("#282A36", loaded.BackgroundHex);
        Assert.Equal("#F8F8F2", loaded.ForegroundHex);
        Assert.True(loaded.IsDark);

        var tokens = loaded.RawTheme.GetTokenColors();
        Assert.NotNull(tokens);
        Assert.Equal(2, tokens!.Count);
        Assert.Contains(tokens, t => ScopeContains(t.GetScope(), "comment"));
        Assert.Contains(tokens, t => ScopeContains(t.GetScope(), "keyword"));

        var parsed = Theme.CreateFromRawTheme(loaded.RawTheme, new RegistryOptions(ThemeName.DarkPlus));
        Assert.NotNull(parsed);
    }

    [Fact]
    public void Load_from_path_reads_vscode_json_file()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xpad-theme-file-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "fixture.json");
            File.WriteAllText(path, VsCodeJson);
            var loaded = TextMateThemeLoader.Load(path);
            Assert.Equal("Fixture VSCode", loaded.Name);
            Assert.Equal("#282A36", loaded.BackgroundHex);
            Assert.True(loaded.IsDark);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best-effort */ }
        }
    }

    [Fact]
    public void Load_rejects_empty_malformed_binary_and_oversized()
    {
        Assert.Throws<InvalidDataException>(() => TextMateThemeLoader.LoadText("   ", "x"));
        Assert.Throws<InvalidDataException>(() => TextMateThemeLoader.LoadText("{ not json", "x"));
        Assert.Throws<InvalidDataException>(() => TextMateThemeLoader.LoadText("bplist00xxxx", "x"));
        Assert.Throws<InvalidDataException>(() => TextMateThemeLoader.LoadText("{\"name\":\"empty\"}", "x"));

        var dir = Path.Combine(Path.GetTempPath(), "xpad-theme-load-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var badExt = Path.Combine(dir, "theme.txt");
            File.WriteAllText(badExt, VsCodeJson);
            Assert.Throws<InvalidDataException>(() => TextMateThemeLoader.Load(badExt));

            var huge = Path.Combine(dir, "huge.json");
            File.WriteAllBytes(huge, Encoding.UTF8.GetBytes(new string('a', TextMateThemeLoader.MaxThemeBytes + 1)));
            Assert.Throws<InvalidDataException>(() => TextMateThemeLoader.Load(huge));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best-effort */ }
        }
    }

    private static bool ScopeContains(object? scope, string value)
    {
        if (scope is string s)
            return s.Contains(value, StringComparison.Ordinal);
        if (scope is System.Collections.IEnumerable items)
        {
            foreach (var item in items)
            {
                if (item is string part && part.Contains(value, StringComparison.Ordinal))
                    return true;
            }
        }

        return false;
    }
}
