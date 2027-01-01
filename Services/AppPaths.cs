using System;
using System.Diagnostics;
using System.IO;

namespace x_pad.Services;

/// <summary>
/// Resolves the X-Pad data directory: portable <c>XPad-data</c> beside the executable
/// when that folder exists and the process is unpackaged; otherwise <c>%APPDATA%/XPad</c>.
/// MSIX / Store installs always use AppData (the package dir is not writable user data).
/// Creating <c>XPad-data</c> does not migrate existing AppData files.
/// </summary>
public static class AppPaths
{
    public const string PortableFolderName = "XPad-data";
    public const string AppDataFolderName = "XPad";

    /// <summary>
    /// Resolves the data root. Optional parameters exist for unit tests so they never
    /// touch the real user profile or process directory.
    /// </summary>
    public static string ResolveDataDirectory(
        string? processDirectory = null,
        bool? isPackaged = null,
        string? appDataDirectory = null)
    {
        var packaged = isPackaged ?? PackageIdentity.IsPackaged();
        if (!packaged)
        {
            var processDir = processDirectory ?? GetProcessDirectory();
            if (!string.IsNullOrWhiteSpace(processDir))
            {
                var portable = Path.Combine(processDir, PortableFolderName);
                if (Directory.Exists(portable))
                    return Path.GetFullPath(portable);
            }
        }

        var appData = appDataDirectory
            ?? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.GetFullPath(Path.Combine(appData, AppDataFolderName));
    }

    public static string DataDirectory => ResolveDataDirectory();

    public static string SettingsPath => Path.Combine(DataDirectory, "settings.json");

    public static string SessionPath => Path.Combine(DataDirectory, "session.json");

    public static string SessionsDirectory => Path.Combine(DataDirectory, "sessions");

    public static string LayoutPath => Path.Combine(DataDirectory, "layout.json");

    public static string RecoveryDirectory => Path.Combine(DataDirectory, "recovery");

    public static string ThemesDirectory => Path.Combine(DataDirectory, "themes");

    public static string CrashLogPath => Path.Combine(DataDirectory, "crash.log");

    public static string? GetProcessDirectory()
    {
        try
        {
            var path = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                path = Process.GetCurrentProcess().MainModule?.FileName;

            if (string.IsNullOrWhiteSpace(path))
                return null;

            return Path.GetDirectoryName(Path.GetFullPath(path));
        }
        catch
        {
            return null;
        }
    }
}
