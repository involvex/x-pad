using System.Collections.ObjectModel;
using System.Text.Json;
using Dock.Model.Avalonia.Controls;
using Dock.Model.Core;
using x_pad.Services;

namespace x_pad.Tests;

public class DockLayoutServiceTests
{
    [Fact]
    public void Constructor_override_sets_LayoutPath()
    {
        var path = Path.Combine(Path.GetTempPath(), "xpad-layout-" + Guid.NewGuid().ToString("N") + ".json");
        var service = new DockLayoutService(path);
        Assert.Equal(path, service.LayoutPath);
    }

    [Fact]
    public void Default_LayoutPath_matches_AppPaths()
    {
        var service = new DockLayoutService();
        Assert.Equal(AppPaths.LayoutPath, service.LayoutPath);
    }

    [Fact]
    public void TrySave_writes_layout_json_with_dock_ids()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xpad-dock-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "layout.json");
        try
        {
            var service = new DockLayoutService(path);
            var root = new RootDock
            {
                Id = "Root",
                VisibleDockables = new ObservableCollection<IDockable>
                {
                    new DocumentDock { Id = "Documents" },
                    new ToolDock { Id = "ExplorerToolDock" }
                }
            };

            Assert.True(service.TrySave(root));
            Assert.True(File.Exists(path));

            var json = File.ReadAllText(path);
            Assert.Contains("Dock.Model.Avalonia.Controls.RootDock", json, StringComparison.Ordinal);
            Assert.Contains("\"Id\": \"Root\"", json, StringComparison.Ordinal);
            Assert.Contains("\"Id\": \"Documents\"", json, StringComparison.Ordinal);
            Assert.Contains("\"Id\": \"ExplorerToolDock\"", json, StringComparison.Ordinal);

            // Serializer output must stay valid JSON even when Avalonia is not running
            // (full Load needs an Avalonia app context and is covered by the desktop app).
            using var doc = JsonDocument.Parse(json);
            Assert.Equal(JsonValueKind.Object, doc.RootElement.ValueKind);
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void TryLoadRoot_returns_null_when_file_missing()
    {
        var path = Path.Combine(Path.GetTempPath(), "xpad-dock-missing-" + Guid.NewGuid().ToString("N") + ".json");
        var service = new DockLayoutService(path);
        Assert.Null(service.TryLoadRoot());
    }

    [Fact]
    public void Delete_removes_layout_file()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xpad-dock-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "layout.json");
        try
        {
            File.WriteAllText(path, "{}");
            var service = new DockLayoutService(path);
            service.Delete();
            Assert.False(File.Exists(path));
        }
        finally
        {
            Cleanup(dir);
        }
    }

    private static void Cleanup(string dir)
    {
        try
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
        catch
        {
            // best-effort
        }
    }
}
