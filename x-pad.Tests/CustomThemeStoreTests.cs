using x_pad.Services;

namespace x_pad.Tests;

public class CustomThemeStoreTests
{
    private const string MiniJson = """
        {
          "name": "Store Theme",
          "colors": { "editor.background": "#111111", "editor.foreground": "#eeeeee" },
          "tokenColors": [
            { "scope": "comment", "settings": { "foreground": "#888888" } }
          ]
        }
        """;

    [Fact]
    public void Import_copies_file_and_lists_display_name()
    {
        using var tmp = new TempThemes();
        var source = tmp.WriteSource("cool-theme.json", MiniJson);
        var id = tmp.Store.Import(source);

        Assert.Equal("cool-theme", id);
        Assert.True(File.Exists(tmp.Store.Resolve(id)));
        var listed = tmp.Store.List();
        Assert.Single(listed);
        Assert.Equal("cool-theme", listed[0].Id);
        Assert.Equal("Store Theme", listed[0].Name);
    }

    [Fact]
    public void Import_collision_appends_numeric_suffix()
    {
        using var tmp = new TempThemes();
        var first = tmp.WriteSource("dup.json", MiniJson);
        var secondDir = Path.Combine(tmp.Root, "other");
        Directory.CreateDirectory(secondDir);
        var second = Path.Combine(secondDir, "dup.json");
        File.WriteAllText(second, MiniJson);

        Assert.Equal("dup", tmp.Store.Import(first));
        Assert.Equal("dup-2", tmp.Store.Import(second));
        Assert.Equal(2, tmp.Store.List().Count);
    }

    [Fact]
    public void SanitizeId_rejects_traversal_and_separators()
    {
        Assert.Equal("evil", CustomThemeStore.SanitizeId("../evil"));
        Assert.Equal("theme", CustomThemeStore.SanitizeId("theme.json"));
        Assert.Equal("", CustomThemeStore.SanitizeId(".."));
        Assert.False(CustomThemeStore.IsSafeId("../x"));
        Assert.False(CustomThemeStore.IsSafeId("a/b"));
        Assert.False(CustomThemeStore.IsSafeId(".."));
        Assert.True(CustomThemeStore.IsSafeId("dracula"));
    }

    [Fact]
    public void Delete_and_missing_resolve()
    {
        using var tmp = new TempThemes();
        var source = tmp.WriteSource("gone.json", MiniJson);
        var id = tmp.Store.Import(source);
        tmp.Store.Delete(id);
        Assert.Null(tmp.Store.Resolve(id));
        Assert.Empty(tmp.Store.List());
        Assert.Null(tmp.Store.Resolve("missing"));
        Assert.Null(tmp.Store.TryLoad("missing"));
    }

    [Fact]
    public void List_skips_corrupt_files()
    {
        using var tmp = new TempThemes();
        tmp.Store.Import(tmp.WriteSource("good.json", MiniJson));
        File.WriteAllText(Path.Combine(tmp.Store.DirectoryPath, "bad.json"), "{ nope");
        var listed = tmp.Store.List();
        Assert.Single(listed);
        Assert.Equal("good", listed[0].Id);
    }

    [Fact]
    public void Resolver_custom_missing_or_corrupt_falls_back_to_dark()
    {
        using var tmp = new TempThemes();
        var missing = EditorThemeResolver.Resolve("Custom:nope", tmp.Store);
        Assert.True(missing.FellBackToDark);
        Assert.Equal("Dark", missing.SettingValue);
        Assert.False(missing.IsCustom);

        File.WriteAllText(Path.Combine(tmp.Store.DirectoryPath, "broken.json"), "{");
        Directory.CreateDirectory(tmp.Store.DirectoryPath);
        File.WriteAllText(Path.Combine(tmp.Store.DirectoryPath, "broken.json"), "{");
        var corrupt = EditorThemeResolver.Resolve("Custom:broken", tmp.Store);
        Assert.True(corrupt.FellBackToDark);
        Assert.Equal("Dark", corrupt.SettingValue);

        var id = tmp.Store.Import(tmp.WriteSource("ok.json", MiniJson));
        var ok = EditorThemeResolver.Resolve("Custom:" + id, tmp.Store);
        Assert.True(ok.IsCustom);
        Assert.False(ok.FellBackToDark);
        Assert.Equal("Custom:ok", ok.SettingValue);
        Assert.Equal("Store Theme", ok.CustomTheme!.Name);

        var builtin = EditorThemeResolver.Resolve("github", tmp.Store);
        Assert.Equal("Github", builtin.SettingValue);
        Assert.False(builtin.IsCustom);
    }

    [Fact]
    public void Import_flattens_include_so_library_load_keeps_parent_tokens()
    {
        using var tmp = new TempThemes();
        var sourceDir = Path.Combine(tmp.Root, "pack");
        Directory.CreateDirectory(sourceDir);
        File.WriteAllText(Path.Combine(sourceDir, "base.json"), """
            {
              "colors": { "editor.background": "#111111", "editor.foreground": "#eeeeee" },
              "tokenColors": [
                { "scope": "comment", "settings": { "foreground": "#888888" } }
              ]
            }
            """);
        var child = Path.Combine(sourceDir, "pack.json");
        File.WriteAllText(child, """
            {
              "name": "Packed",
              "include": "./base.json",
              "tokenColors": [
                { "scope": "keyword", "settings": { "foreground": "#ff79c6" } }
              ]
            }
            """);

        var id = tmp.Store.Import(child);
        var loaded = tmp.Store.TryLoad(id);
        Assert.NotNull(loaded);
        Assert.Equal("Packed", loaded!.Name);
        Assert.Equal("#111111", loaded.BackgroundHex);
        var stored = File.ReadAllText(tmp.Store.Resolve(id)!);
        Assert.DoesNotContain("\"include\"", stored, StringComparison.Ordinal);
        Assert.Contains("comment", stored, StringComparison.Ordinal);
        Assert.Contains("keyword", stored, StringComparison.Ordinal);
    }

    [Fact]
    public void TryLoad_returns_imported_theme()
    {
        using var tmp = new TempThemes();
        var id = tmp.Store.Import(tmp.WriteSource("load-me.json", MiniJson));
        var loaded = tmp.Store.TryLoad(id);
        Assert.NotNull(loaded);
        Assert.Equal("Store Theme", loaded!.Name);
        Assert.Equal("#111111", loaded.BackgroundHex);
    }

    [Fact]
    public void Import_binary_tmTheme_normalizes_library_json()
    {
        using var tmp = new TempThemes();
        var source = Path.Combine(tmp.Root, "binary.tmTheme");
        File.WriteAllBytes(source, Convert.FromBase64String(BinaryTwinBase64));

        var id = tmp.Store.Import(source);
        Assert.Equal("binary", id);
        var stored = tmp.Store.Resolve(id);
        Assert.NotNull(stored);
        Assert.Equal(".json", Path.GetExtension(stored), StringComparer.OrdinalIgnoreCase);
        Assert.StartsWith("{", File.ReadAllText(stored!).TrimStart());

        var loaded = tmp.Store.TryLoad(id);
        Assert.NotNull(loaded);
        Assert.Equal("Fixture Dark", loaded!.Name);
        Assert.Contains(tmp.Store.List(), item => item.Id == id && item.Name == "Fixture Dark");
    }

    [Fact]
    public void Watcher_lists_theme_dropped_into_library()
    {
        using var tmp = new TempThemes();
        using var signaled = new ManualResetEventSlim(false);
        tmp.Store.Changed += (_, _) => signaled.Set();

        var dropped = Path.Combine(tmp.Store.DirectoryPath, "dropped.json");
        File.WriteAllText(dropped, MiniJson);

        CustomThemeInfo? found = null;
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline)
        {
            found = tmp.Store.List().FirstOrDefault(item => item.Id == "dropped");
            if (found != null && signaled.IsSet)
                break;
            Thread.Sleep(50);
        }

        Assert.NotNull(found);
        Assert.Equal("Store Theme", found!.Name);
        Assert.True(signaled.Wait(TimeSpan.FromSeconds(5)));
    }

    private const string BinaryTwinBase64 =
        "YnBsaXN0MDDSAQIDBFRuYW1lWHNldHRpbmdzXEZpeHR1cmUgRGFya6IFC9ECBtIHCAkKWmJhY2tncm91bmRaZm9yZWdyb3VuZFcjMUUxRTFFVyNENEQ0RDTSDAINDlVzY29wZVdjb21tZW500QgPVyM2QTk5NTUIDRIbKCsuMz5JUVleZGxvAAAAAAAAAQEAAAAAAAAAEAAAAAAAAAAAAAAAAAAAAHc=";

    private sealed class TempThemes : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "xpad-themes-" + Guid.NewGuid().ToString("N"));
        public CustomThemeStore Store { get; }

        public TempThemes()
        {
            Directory.CreateDirectory(Root);
            Store = new CustomThemeStore(Path.Combine(Root, "themes"));
            Directory.CreateDirectory(Store.DirectoryPath);
        }

        public string WriteSource(string name, string contents)
        {
            var path = Path.Combine(Root, name);
            File.WriteAllText(path, contents);
            return path;
        }

        public void Dispose()
        {
            Store.Dispose();
            try { Directory.Delete(Root, recursive: true); } catch { /* best-effort */ }
        }
    }
}
