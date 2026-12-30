using System.Text.Json;
using x_pad.Models;
using x_pad.Services;

namespace x_pad.Tests;

public class MultiCursorSettingsTests
{
    [Fact]
    public void AppSettings_enables_multi_cursor_by_default()
    {
        Assert.True(new AppSettings().MultiCursorEnabled);
    }

    [Fact]
    public void Missing_json_property_keeps_default_on()
    {
        var loaded = JsonSerializer.Deserialize<AppSettings>("{}", new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });
        Assert.NotNull(loaded);
        Assert.True(loaded!.MultiCursorEnabled);
    }

    [Fact]
    public void Explicit_false_in_settings_file_opts_out()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xpad-multicursor-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "settings.json");
        try
        {
            File.WriteAllText(path, """{ "multiCursorEnabled": false }""");
            var settings = new SettingsService(path);
            Assert.False(settings.Current.MultiCursorEnabled);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best-effort */ }
        }
    }
}
