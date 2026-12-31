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
    public void LoadText_semanticTokenColors_become_token_scopes()
    {
        const string json = """
            {
              "name": "Semantic Fixture",
              "colors": { "editor.background": "#101010", "editor.foreground": "#eeeeee" },
              "tokenColors": [
                { "scope": "comment", "settings": { "foreground": "#888888" } }
              ],
              "semanticTokenColors": {
                "function": "#ff79c6",
                "variable.readonly": { "foreground": "#8be9fd", "fontStyle": "italic" }
              }
            }
            """;

        var loaded = TextMateThemeLoader.LoadText(json, "fallback");
        var tokens = loaded.RawTheme.GetTokenColors();
        Assert.NotNull(tokens);
        Assert.True(tokens!.Count >= 3);
        Assert.Contains(tokens, t => ScopeContains(t.GetScope(), "comment"));
        Assert.Contains(tokens, t => ScopeContains(t.GetScope(), "entity.name.function"));
        Assert.Contains(tokens, t => ScopeContains(t.GetScope(), "variable.readonly"));
    }

    [Fact]
    public void Load_resolves_include_and_child_overrides_colors()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xpad-theme-include-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "base.json"), """
                {
                  "name": "Base",
                  "colors": { "editor.background": "#111111", "editor.foreground": "#dddddd" },
                  "tokenColors": [
                    { "scope": "comment", "settings": { "foreground": "#666666" } }
                  ]
                }
                """);
            var child = Path.Combine(dir, "child.json");
            File.WriteAllText(child, """
                {
                  "name": "Child Theme",
                  "include": "./base.json",
                  "colors": { "editor.background": "#282a36" },
                  "tokenColors": [
                    { "scope": "keyword", "settings": { "foreground": "#ff79c6" } }
                  ],
                  "semanticTokenColors": { "string": "#f1fa8c" }
                }
                """);

            var loaded = TextMateThemeLoader.Load(child);
            Assert.Equal("Child Theme", loaded.Name);
            Assert.Equal("#282A36", loaded.BackgroundHex);
            Assert.Equal("#DDDDDD", loaded.ForegroundHex);

            var tokens = loaded.RawTheme.GetTokenColors();
            Assert.NotNull(tokens);
            Assert.Contains(tokens!, t => ScopeContains(t.GetScope(), "comment"));
            Assert.Contains(tokens!, t => ScopeContains(t.GetScope(), "keyword"));
            Assert.Contains(tokens!, t => ScopeContains(t.GetScope(), "string"));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best-effort */ }
        }
    }

    [Fact]
    public void Load_falls_back_when_include_is_missing_or_escapes()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xpad-theme-include-bad-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var missing = Path.Combine(dir, "missing-include.json");
            File.WriteAllText(missing, """
                {
                  "name": "Standalone",
                  "include": "./does-not-exist.json",
                  "colors": { "editor.background": "#010101", "editor.foreground": "#fefefe" },
                  "tokenColors": [
                    { "scope": "comment", "settings": { "foreground": "#777777" } }
                  ]
                }
                """);
            var loaded = TextMateThemeLoader.Load(missing);
            Assert.Equal("Standalone", loaded.Name);
            Assert.Equal("#010101", loaded.BackgroundHex);

            var nested = Path.Combine(dir, "nested");
            Directory.CreateDirectory(nested);
            File.WriteAllText(Path.Combine(dir, "outside.json"), """
                {
                  "colors": { "editor.background": "#000000", "editor.foreground": "#ffffff" },
                  "tokenColors": [ { "scope": "comment", "settings": { "foreground": "#111111" } } ]
                }
                """);
            var escape = Path.Combine(nested, "escape.json");
            File.WriteAllText(escape, """
                {
                  "name": "Escaped",
                  "include": "../outside.json",
                  "colors": { "editor.background": "#020202", "editor.foreground": "#eeeeee" },
                  "tokenColors": [
                    { "scope": "keyword", "settings": { "foreground": "#abcdef" } }
                  ]
                }
                """);
            var escaped = TextMateThemeLoader.Load(escape);
            Assert.Equal("Escaped", escaped.Name);
            Assert.Equal("#020202", escaped.BackgroundHex);
            Assert.DoesNotContain(escaped.RawTheme.GetTokenColors()!, t => ScopeContains(t.GetScope(), "comment"));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best-effort */ }
        }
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

            var malformedBinary = Path.Combine(dir, "broken.tmTheme");
            File.WriteAllBytes(malformedBinary, Encoding.ASCII.GetBytes("bplist00xxxx"));
            Assert.Throws<InvalidDataException>(() => TextMateThemeLoader.Load(malformedBinary));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best-effort */ }
        }
    }

    [Fact]
    public void Load_binary_tmTheme_matches_xml_twin()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xpad-theme-bplist-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var xmlPath = Path.Combine(dir, "twin.tmTheme");
            File.WriteAllText(xmlPath, BinaryTwinXml);
            var binaryPath = Path.Combine(dir, "binary.tmTheme");
            File.WriteAllBytes(binaryPath, Convert.FromBase64String(BinaryTwinBase64));

            var xml = TextMateThemeLoader.Load(xmlPath);
            var binary = TextMateThemeLoader.Load(binaryPath);
            Assert.Equal(xml.Name, binary.Name);
            Assert.Equal(xml.BackgroundHex, binary.BackgroundHex);
            Assert.Equal(xml.ForegroundHex, binary.ForegroundHex);
            Assert.Equal(xml.IsDark, binary.IsDark);
            Assert.Equal(xml.RawTheme.GetSettings()!.Count, binary.RawTheme.GetSettings()!.Count);
            Assert.Equal("Fixture Dark", binary.Name);
            Assert.Equal("#1E1E1E", binary.BackgroundHex);
            Assert.Equal("#D4D4D4", binary.ForegroundHex);
            Assert.True(binary.IsDark);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best-effort */ }
        }
    }

    private const string BinaryTwinXml = """
        <?xml version="1.0" encoding="UTF-8"?>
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

    // Python plistlib binary encoding of BinaryTwinXml.
    private const string BinaryTwinBase64 =
        "YnBsaXN0MDDSAQIDBFRuYW1lWHNldHRpbmdzXEZpeHR1cmUgRGFya6IFC9ECBtIHCAkKWmJhY2tncm91bmRaZm9yZWdyb3VuZFcjMUUxRTFFVyNENEQ0RDTSDAINDlVzY29wZVdjb21tZW500QgPVyM2QTk5NTUIDRIbKCsuMz5JUVleZGxvAAAAAAAAAQEAAAAAAAAAEAAAAAAAAAAAAAAAAAAAAHc=";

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
