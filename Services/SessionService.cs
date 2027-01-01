using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace x_pad.Services;

public sealed class SessionTabState
{
    public string Path { get; set; } = "";
    public string? Title { get; set; }
    /// <summary>When set, restore from this text instead of reading the path from disk.</summary>
    public string? Text { get; set; }
    public bool IsDirty { get; set; }
    public string EncodingName { get; set; } = "UTF-8";
    public bool HasBom { get; set; }
    public string LineEnding { get; set; } = "LF";
    public bool InsertSpaces { get; set; } = true;
    public string? LanguageOverrideExtension { get; set; }
    public int Line { get; set; } = 1;
    public int Column { get; set; } = 1;
    public bool IsPinned { get; set; }
    public bool IsSplit { get; set; }
    public bool SplitVertical { get; set; } = true;
    public bool SyncScroll { get; set; }
    public bool SyncCursor { get; set; }
}

public sealed class SessionState
{
    public List<SessionTabState> Tabs { get; set; } = [];
    public string? SelectedPath { get; set; }
    public int SelectedIndex { get; set; } = -1;
    /// <summary>Workspace folder captured for named snapshots. Startup restore ignores this field.</summary>
    public string? WorkspaceRoot { get; set; }

    /// <summary>Legacy flat path list from older builds.</summary>
    public List<string> Files { get; set; } = [];
}

public enum NamedSessionLoadStatus
{
    Ok,
    Missing,
    Unreadable
}

public readonly record struct NamedSessionLoadResult(
    NamedSessionLoadStatus Status,
    SessionState? State,
    Exception? Error);

public enum NamedSessionSaveStatus
{
    Saved,
    AlreadyExists,
    Failed
}

public class SessionService
{
    private readonly string _sessionPath;
    private readonly string _sessionsDirectory;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly char[] DirectorySeparators = ['/', '\\'];
    // Keep named sessions portable even when a name is legal on the current OS.
    private static readonly char[] WindowsInvalidFileNameChars =
        ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];
    private static readonly HashSet<string> WindowsReservedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        "COM¹", "COM²", "COM³", "LPT¹", "LPT²", "LPT³"
    };
    private static readonly ConcurrentDictionary<string, object> NamedSessionGates =
        new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, object> SessionWriteGates =
        new(StringComparer.OrdinalIgnoreCase);

    public SessionService() : this(null)
    {
    }

    public SessionService(string? sessionPath)
    {
        _sessionPath = string.IsNullOrWhiteSpace(sessionPath)
            ? AppPaths.SessionPath
            : sessionPath;

        var dir = Path.GetDirectoryName(_sessionPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        // Named snapshots live beside the automatic session file so tests that
        // inject a temp session.json never touch the real user data folder.
        _sessionsDirectory = string.IsNullOrWhiteSpace(sessionPath)
            ? AppPaths.SessionsDirectory
            : Path.Combine(string.IsNullOrEmpty(dir) ? "." : dir, "sessions");
    }

    public void SaveSession(SessionState state)
    {
        try
        {
            lock (SessionWriteGate)
                WriteSessionFile(_sessionPath, state);
        }
        catch
        {
            // Ignore session write failures
        }
    }

    public SessionState LoadSession()
    {
        try
        {
            if (!File.Exists(_sessionPath))
                return new SessionState();

            return ReadSessionFile(_sessionPath) ?? new SessionState();
        }
        catch
        {
            return new SessionState();
        }
    }

    /// <summary>Backward-compatible helper used by older call sites/tests.</summary>
    public List<string> LoadSessionPaths() =>
        LoadSession().Tabs.Select(t => t.Path).Where(p => !string.IsNullOrWhiteSpace(p)).ToList();

    public bool SaveNamedSession(string name, SessionState state) =>
        TrySaveNamedSession(name, state, overwrite: true) == NamedSessionSaveStatus.Saved;

    public NamedSessionSaveStatus TrySaveNamedSession(string name, SessionState state, bool overwrite)
    {
        var normalized = NormalizeSessionName(name);
        try
        {
            lock (NamedSessionGate)
            {
                Directory.CreateDirectory(_sessionsDirectory);
                var existing = ResolveNamedSessionPath(normalized);
                if (existing != null && !overwrite)
                    return NamedSessionSaveStatus.AlreadyExists;

                var path = existing ?? Path.Combine(_sessionsDirectory, normalized + ".json");
                WriteSessionFile(path, state);
                return NamedSessionSaveStatus.Saved;
            }
        }
        catch
        {
            return NamedSessionSaveStatus.Failed;
        }
    }

    public SessionState? LoadNamedSession(string name)
    {
        var result = TryLoadNamedSession(name);
        return result.Status == NamedSessionLoadStatus.Ok ? result.State : null;
    }

    public NamedSessionLoadResult TryLoadNamedSession(string name)
    {
        var normalized = NormalizeSessionName(name);
        try
        {
            lock (NamedSessionGate)
            {
                if (!TryGetSessionsDirectoryState(out var directoryExists, out var directoryError))
                    return new NamedSessionLoadResult(NamedSessionLoadStatus.Unreadable, null, directoryError);
                if (!directoryExists)
                    return new NamedSessionLoadResult(NamedSessionLoadStatus.Missing, null, null);

                var path = ResolveNamedSessionPath(normalized);
                if (path == null)
                    return new NamedSessionLoadResult(NamedSessionLoadStatus.Missing, null, null);

                try
                {
                    var state = ReadSessionFile(path);
                    if (state == null || !IsUsableSessionState(state))
                        return new NamedSessionLoadResult(NamedSessionLoadStatus.Unreadable, null, null);
                    return new NamedSessionLoadResult(NamedSessionLoadStatus.Ok, state, null);
                }
                catch (FileNotFoundException)
                {
                    return new NamedSessionLoadResult(NamedSessionLoadStatus.Missing, null, null);
                }
                catch (DirectoryNotFoundException)
                {
                    return new NamedSessionLoadResult(NamedSessionLoadStatus.Missing, null, null);
                }
                catch (Exception ex)
                {
                    return new NamedSessionLoadResult(NamedSessionLoadStatus.Unreadable, null, ex);
                }
            }
        }
        catch (ArgumentException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new NamedSessionLoadResult(NamedSessionLoadStatus.Unreadable, null, ex);
        }
    }

    public IReadOnlyList<string> ListNamedSessions()
    {
        try
        {
            lock (NamedSessionGate)
            {
                if (!Directory.Exists(_sessionsDirectory))
                    return [];

                return Directory.EnumerateFiles(_sessionsDirectory, "*.json")
                    .Select(Path.GetFileNameWithoutExtension)
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Select(n => n!)
                    .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
        }
        catch
        {
            return [];
        }
    }

    public bool DeleteNamedSession(string name)
    {
        var normalized = NormalizeSessionName(name);
        try
        {
            lock (NamedSessionGate)
            {
                var path = ResolveNamedSessionPath(normalized);
                if (path == null || !File.Exists(path))
                    return false;

                File.Delete(path);
                return true;
            }
        }
        catch
        {
            return false;
        }
    }

    public bool NamedSessionExists(string name) =>
        TryNamedSessionExists(name, out var exists, out _) && exists;

    public bool TryNamedSessionExists(string name, out bool exists, out Exception? error)
    {
        exists = false;
        error = null;
        var normalized = NormalizeSessionName(name);
        try
        {
            lock (NamedSessionGate)
            {
                if (!TryGetSessionsDirectoryState(out var directoryExists, out error))
                    return false;
                exists = directoryExists && ResolveNamedSessionPath(normalized) != null;
                return true;
            }
        }
        catch (ArgumentException)
        {
            throw;
        }
        catch (Exception ex)
        {
            error = ex;
            return false;
        }
    }

    public static string NormalizeSessionName(string? name)
    {
        if (name == null)
            throw new ArgumentException("Session name is required.", nameof(name));

        var trimmed = name.Trim();
        if (trimmed.Length == 0)
            throw new ArgumentException("Session name is required.", nameof(name));

        if (trimmed is "." or "..")
            throw new ArgumentException("Session name is not a valid file name.", nameof(name));

        if (trimmed.IndexOfAny(DirectorySeparators) >= 0)
            throw new ArgumentException("Session name cannot contain path separators.", nameof(name));

        if (trimmed.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            trimmed.IndexOfAny(WindowsInvalidFileNameChars) >= 0 ||
            trimmed.Any(ch => char.IsControl(ch)))
            throw new ArgumentException("Session name contains invalid file-name characters.", nameof(name));

        if (trimmed.EndsWith('.') || trimmed.EndsWith(' '))
            throw new ArgumentException("Session name cannot end with a dot or space.", nameof(name));

        var stem = trimmed;
        var dot = trimmed.IndexOf('.');
        if (dot >= 0)
            stem = trimmed[..dot];
        if (WindowsReservedDeviceNames.Contains(stem))
            throw new ArgumentException("Session name is a reserved Windows device name.", nameof(name));

        return trimmed;
    }

    public static bool TryNormalizeSessionName(string? name, out string normalized, out string? error)
    {
        try
        {
            normalized = NormalizeSessionName(name);
            error = null;
            return true;
        }
        catch (ArgumentException ex)
        {
            normalized = "";
            error = ex.Message;
            return false;
        }
    }

    private object NamedSessionGate =>
        NamedSessionGates.GetOrAdd(Path.GetFullPath(_sessionsDirectory), static _ => new object());

    private object SessionWriteGate =>
        SessionWriteGates.GetOrAdd(Path.GetFullPath(_sessionPath), static _ => new object());

    private bool TryGetSessionsDirectoryState(out bool exists, out Exception? error)
    {
        exists = false;
        error = null;
        try
        {
            _ = Directory.GetFileSystemEntries(_sessionsDirectory);
            exists = true;
            return true;
        }
        catch (DirectoryNotFoundException)
        {
            exists = false;
            return true;
        }
        catch (Exception ex)
        {
            error = ex;
            return false;
        }
    }

    private string? ResolveNamedSessionPath(string normalized)
    {
        try
        {
            _ = Directory.GetFileSystemEntries(_sessionsDirectory);
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }

        var expected = Path.Combine(_sessionsDirectory, normalized + ".json");
        try
        {
            using var stream = File.Open(expected, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return EnsureInsideSessionsDirectory(expected);
        }
        catch (FileNotFoundException)
        {
            // Fall through to a case-insensitive scan.
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }

        foreach (var file in Directory.EnumerateFiles(_sessionsDirectory, "*.json"))
        {
            var existing = Path.GetFileNameWithoutExtension(file);
            if (string.Equals(existing, normalized, StringComparison.OrdinalIgnoreCase))
                return EnsureInsideSessionsDirectory(file);
        }

        return null;
    }

    private string EnsureInsideSessionsDirectory(string path)
    {
        var full = Path.GetFullPath(path);
        var root = Path.GetFullPath(_sessionsDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Named session path escaped the sessions directory.");
        return full;
    }

    private static void WriteSessionFile(string path, SessionState state)
    {
        // Keep Files in sync for older readers / quick inspection.
        state.Files = state.Tabs
            .Select(t => t.Path)
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .ToList();
        var json = JsonSerializer.Serialize(state, JsonOptions);
        var tempPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, path, overwrite: true);
        }
        catch
        {
            try
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
            catch
            {
                // Ignore leftover temp cleanup failures
            }

            throw;
        }
    }

    private static SessionState? ReadSessionFile(string path)
    {
        var json = File.ReadAllText(path);
        var state = JsonSerializer.Deserialize<SessionState>(json) ?? new SessionState();
        NormalizeSessionState(state);
        return state;
    }

    public static bool IsUsableSessionState(SessionState? state)
    {
        if (state == null)
            return false;

        NormalizeSessionState(state);
        return state.Tabs.TrueForAll(tab => tab != null);
    }

    private static void NormalizeSessionState(SessionState state)
    {
        state.Tabs ??= [];
        state.Files ??= [];

        if (state.Tabs.Count == 0 && state.Files.Count > 0)
        {
            state.Tabs = state.Files
                .Where(f => !string.IsNullOrWhiteSpace(f))
                .Select(f => new SessionTabState { Path = f })
                .ToList();
        }
    }
}
