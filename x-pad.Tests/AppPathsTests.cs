using x_pad.Services;

namespace x_pad.Tests;

public class AppPathsTests
{
    [Fact]
    public void ResolveDataDirectory_uses_appdata_when_portable_folder_missing()
    {
        var processDir = Path.Combine(Path.GetTempPath(), "xpad-apppaths-" + Guid.NewGuid().ToString("N"));
        var appData = Path.Combine(Path.GetTempPath(), "xpad-appdata-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(processDir);
        Directory.CreateDirectory(appData);
        try
        {
            var resolved = AppPaths.ResolveDataDirectory(processDir, isPackaged: false, appDataDirectory: appData);
            Assert.Equal(
                Path.GetFullPath(Path.Combine(appData, AppPaths.AppDataFolderName)),
                resolved);
        }
        finally
        {
            Cleanup(processDir);
            Cleanup(appData);
        }
    }

    [Fact]
    public void ResolveDataDirectory_uses_portable_folder_when_present()
    {
        var processDir = Path.Combine(Path.GetTempPath(), "xpad-apppaths-" + Guid.NewGuid().ToString("N"));
        var appData = Path.Combine(Path.GetTempPath(), "xpad-appdata-" + Guid.NewGuid().ToString("N"));
        var portable = Path.Combine(processDir, AppPaths.PortableFolderName);
        Directory.CreateDirectory(portable);
        Directory.CreateDirectory(appData);
        try
        {
            var resolved = AppPaths.ResolveDataDirectory(processDir, isPackaged: false, appDataDirectory: appData);
            Assert.Equal(Path.GetFullPath(portable), resolved);
        }
        finally
        {
            Cleanup(processDir);
            Cleanup(appData);
        }
    }

    [Fact]
    public void ResolveDataDirectory_ignores_portable_folder_when_packaged()
    {
        var processDir = Path.Combine(Path.GetTempPath(), "xpad-apppaths-" + Guid.NewGuid().ToString("N"));
        var appData = Path.Combine(Path.GetTempPath(), "xpad-appdata-" + Guid.NewGuid().ToString("N"));
        var portable = Path.Combine(processDir, AppPaths.PortableFolderName);
        Directory.CreateDirectory(portable);
        Directory.CreateDirectory(appData);
        try
        {
            var resolved = AppPaths.ResolveDataDirectory(processDir, isPackaged: true, appDataDirectory: appData);
            Assert.Equal(
                Path.GetFullPath(Path.Combine(appData, AppPaths.AppDataFolderName)),
                resolved);
        }
        finally
        {
            Cleanup(processDir);
            Cleanup(appData);
        }
    }

    [Fact]
    public void Child_paths_live_under_resolved_data_directory()
    {
        var root = AppPaths.DataDirectory;
        Assert.Equal(Path.Combine(root, "settings.json"), AppPaths.SettingsPath);
        Assert.Equal(Path.Combine(root, "session.json"), AppPaths.SessionPath);
        Assert.Equal(Path.Combine(root, "sessions"), AppPaths.SessionsDirectory);
        Assert.Equal(Path.Combine(root, "layout.json"), AppPaths.LayoutPath);
        Assert.Equal(Path.Combine(root, "recovery"), AppPaths.RecoveryDirectory);
        Assert.Equal(Path.Combine(root, "themes"), AppPaths.ThemesDirectory);
        Assert.Equal(Path.Combine(root, "crash.log"), AppPaths.CrashLogPath);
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
