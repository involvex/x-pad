using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using x_pad.Models;

namespace x_pad.Services;

public class FileService
{
    public Task<FileSnapshot> ReadFileAsync(string path) =>
        Task.FromResult(ReadFile(path));

    public FileSnapshot ReadFile(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var (encoding, hasBom, text) = Decode(bytes);
        var info = new FileInfo(path);
        var isReadOnly = (info.Attributes & FileAttributes.ReadOnly) != 0;
        return new FileSnapshot
        {
            Text = text,
            Encoding = encoding,
            EncodingName = FormatEncodingName(encoding, hasBom),
            HasBom = hasBom,
            LineEnding = LineEndingKindExtensions.Detect(text),
            LastWriteTimeUtc = info.LastWriteTimeUtc,
            SourceBytes = bytes,
            IsReadOnly = isReadOnly,
            IsLargeFile = LargeFilePolicy.IsLarge(bytes.LongLength)
        };
    }

    /// <summary>Re-decode previously read bytes with an explicit encoding choice.</summary>
    public static (Encoding Encoding, bool HasBom, string Text) DecodeWith(
        byte[] bytes,
        Encoding encoding,
        bool hasBom)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        ArgumentNullException.ThrowIfNull(encoding);

        var offset = 0;
        var length = bytes.Length;
        if (hasBom)
        {
            var preamble = encoding.GetPreamble();
            if (preamble.Length == 0)
            {
                if (encoding is UTF8Encoding)
                    preamble = [0xEF, 0xBB, 0xBF];
                else if (encoding.CodePage == 1200)
                    preamble = [0xFF, 0xFE];
                else if (encoding.CodePage == 1201)
                    preamble = [0xFE, 0xFF];
            }

            if (preamble.Length > 0 &&
                bytes.Length >= preamble.Length &&
                StartsWith(bytes, preamble))
            {
                offset = preamble.Length;
                length = bytes.Length - offset;
            }
        }

        var text = encoding.GetString(bytes, offset, length);
        return (encoding, hasBom, text);
    }

    private static bool StartsWith(byte[] bytes, byte[] prefix)
    {
        for (var i = 0; i < prefix.Length; i++)
        {
            if (bytes[i] != prefix[i])
                return false;
        }

        return true;
    }

    public Task WriteFileAsync(
        string path,
        string text,
        Encoding encoding,
        bool hasBom,
        LineEndingKind lineEnding,
        bool backupExisting = false)
    {
        if (backupExisting)
            TryCreateBackup(path);

        var normalized = NormalizeLineEndings(text, lineEnding);
        var payload = Encode(normalized, encoding, hasBom);
        return File.WriteAllBytesAsync(path, payload);
    }

    /// <summary>
    /// Copies an existing file to path.bak (overwrites previous backup).
    /// </summary>
    public static bool TryCreateBackup(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return false;

            var backupPath = path + ".bak";
            File.Copy(path, backupPath, overwrite: true);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static (Encoding Encoding, bool HasBom, string Text) Decode(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            var text = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            return (new UTF8Encoding(false), true, text);
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            var encoding = new UnicodeEncoding(false, true);
            var text = encoding.GetString(bytes, 2, bytes.Length - 2);
            return (encoding, true, text);
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            var encoding = new UnicodeEncoding(true, true);
            var text = encoding.GetString(bytes, 2, bytes.Length - 2);
            return (encoding, true, text);
        }

        // Heuristic: UTF-16 LE without BOM (many nulls on odd indexes)
        if (LooksLikeUtf16Le(bytes))
        {
            var encoding = new UnicodeEncoding(false, false);
            return (encoding, false, encoding.GetString(bytes));
        }

        if (LooksLikeUtf16Be(bytes))
        {
            var encoding = new UnicodeEncoding(true, false);
            return (encoding, false, encoding.GetString(bytes));
        }

        var utf8 = new UTF8Encoding(false, throwOnInvalidBytes: true);
        try
        {
            return (utf8, false, utf8.GetString(bytes));
        }
        catch (DecoderFallbackException)
        {
            return (Encoding.Latin1, false, Encoding.Latin1.GetString(bytes));
        }
    }

    public static byte[] Encode(string text, Encoding encoding, bool hasBom)
    {
        var body = encoding.GetBytes(text);
        if (!hasBom)
            return body;

        var preamble = encoding.GetPreamble();
        if (preamble.Length == 0)
        {
            if (encoding is UTF8Encoding)
                preamble = [0xEF, 0xBB, 0xBF];
            else if (encoding.CodePage == 1200)
                preamble = [0xFF, 0xFE];
            else if (encoding.CodePage == 1201)
                preamble = [0xFE, 0xFF];
        }

        if (preamble.Length == 0)
            return body;

        var result = new byte[preamble.Length + body.Length];
        Buffer.BlockCopy(preamble, 0, result, 0, preamble.Length);
        Buffer.BlockCopy(body, 0, result, preamble.Length, body.Length);
        return result;
    }

    public static string NormalizeLineEndings(string text, LineEndingKind lineEnding)
    {
        var unified = text.Replace("\r\n", "\n").Replace('\r', '\n');
        return lineEnding switch
        {
            LineEndingKind.Crlf => unified.Replace("\n", "\r\n"),
            LineEndingKind.Cr => unified.Replace("\n", "\r"),
            _ => unified
        };
    }

    public static string FormatEncodingName(Encoding encoding, bool hasBom)
    {
        var name = encoding switch
        {
            UTF8Encoding => "UTF-8",
            UnicodeEncoding u when u.CodePage == 1200 => "UTF-16 LE",
            UnicodeEncoding u when u.CodePage == 1201 => "UTF-16 BE",
            _ => encoding.WebName.ToUpperInvariant()
        };
        return hasBom ? $"{name} BOM" : name;
    }

    public static Encoding CreateUtf8(bool bom) => new UTF8Encoding(bom);

    /// <summary>
    /// Creates an empty UTF-8 file (no BOM, LF). Creates parent directories as needed.
    /// </summary>
    public async Task CreateEmptyFileAsync(string path, bool overwrite, bool ignoreIfExists)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (File.Exists(path))
        {
            if (ignoreIfExists)
                return;
            if (!overwrite)
                throw new IOException($"File already exists: {path}");
        }

        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        await WriteFileAsync(
            path,
            "",
            CreateUtf8(false),
            hasBom: false,
            LineEndingKind.Lf);
    }

    /// <summary>Moves a file; optionally overwrites the destination.</summary>
    public void RenameFile(string oldPath, string newPath, bool overwrite, bool ignoreIfExists)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(oldPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(newPath);

        if (!File.Exists(oldPath))
            throw new FileNotFoundException("Source file not found", oldPath);

        if (File.Exists(newPath))
        {
            if (ignoreIfExists)
                return;
            if (!overwrite)
                throw new IOException($"File already exists: {newPath}");
            File.Delete(newPath);
        }

        var dir = Path.GetDirectoryName(newPath);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        File.Move(oldPath, newPath);
    }

    /// <summary>Deletes a file, or a directory when <paramref name="recursive"/> is true.</summary>
    public void DeletePath(string path, bool recursive, bool ignoreIfNotExists)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (File.Exists(path))
        {
            File.Delete(path);
            return;
        }

        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive);
            return;
        }

        if (!ignoreIfNotExists)
            throw new FileNotFoundException("Path not found", path);
    }

    /// <summary>Creates a directory (and parents). No-op if it already exists.</summary>
    public void CreateDirectory(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Directory.CreateDirectory(path);
    }

    /// <summary>Copies a file or directory tree. Overwrites when <paramref name="overwrite"/> is true.</summary>
    public void CopyPath(string source, string destination, bool overwrite)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(destination);
        if (File.Exists(source))
        {
            var dir = Path.GetDirectoryName(destination);
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir);
            File.Copy(source, destination, overwrite);
            return;
        }
        if (Directory.Exists(source))
        {
            CopyDirectory(source, destination, overwrite);
            return;
        }
        throw new FileNotFoundException("Source path not found", source);
    }

    private static void CopyDirectory(string source, string destination, bool overwrite)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source))
        {
            var name = Path.GetFileName(file);
            File.Copy(file, Path.Combine(destination, name), overwrite);
        }
        foreach (var dir in Directory.EnumerateDirectories(source))
        {
            var name = Path.GetFileName(dir);
            CopyDirectory(dir, Path.Combine(destination, name), overwrite);
        }
    }

    /// <summary>Moves a file or directory. Overwrites the destination when requested.</summary>
    public void MovePath(string source, string destination, bool overwrite)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(destination);
        if (File.Exists(source))
        {
            var dir = Path.GetDirectoryName(destination);
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir);
            if (File.Exists(destination))
            {
                if (!overwrite)
                    throw new IOException($"Destination already exists: {destination}");
                File.Delete(destination);
            }
            File.Move(source, destination);
            return;
        }
        if (Directory.Exists(source))
        {
            if (Directory.Exists(destination))
            {
                if (!overwrite)
                    throw new IOException($"Destination already exists: {destination}");
                Directory.Delete(destination, recursive: true);
            }
            var parent = Path.GetDirectoryName(destination);
            if (!string.IsNullOrWhiteSpace(parent))
                Directory.CreateDirectory(parent);
            Directory.Move(source, destination);
            return;
        }
        throw new FileNotFoundException("Source path not found", source);
    }

    /// <summary>Deletes a path, sending to the recycle bin on Windows; permanent delete elsewhere.</summary>
    public void DeleteToRecycleBin(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!OperatingSystem.IsWindows())
        {
            DeletePath(path, recursive: true, ignoreIfNotExists: false);
            return;
        }

        if (File.Exists(path))
        {
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(
                path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            return;
        }

        if (Directory.Exists(path))
        {
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(
                path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            return;
        }

        throw new FileNotFoundException("Path not found", path);
    }

    /// <summary>
    /// Returns true when <paramref name="path"/> is the workspace root or a descendant of it.
    /// </summary>
    public static bool IsInsideRoot(string root, string path)
    {
        if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(path))
            return false;
        try
        {
            var fullRootTrimmed = Path.GetFullPath(root)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var fullRoot = fullRootTrimmed + Path.DirectorySeparatorChar;
            var fullPath = Path.GetFullPath(path);
            if (fullPath.Equals(fullRootTrimmed, StringComparison.OrdinalIgnoreCase))
                return true;
            return fullPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static bool LooksLikeUtf16Le(byte[] bytes)
    {
        if (bytes.Length < 4 || bytes.Length % 2 != 0)
            return false;
        var nullOdd = 0;
        var sample = Math.Min(bytes.Length, 64);
        for (var i = 1; i < sample; i += 2)
        {
            if (bytes[i] == 0)
                nullOdd++;
        }
        return nullOdd >= sample / 4;
    }

    private static bool LooksLikeUtf16Be(byte[] bytes)
    {
        if (bytes.Length < 4 || bytes.Length % 2 != 0)
            return false;
        var nullEven = 0;
        var sample = Math.Min(bytes.Length, 64);
        for (var i = 0; i < sample; i += 2)
        {
            if (bytes[i] == 0)
                nullEven++;
        }
        return nullEven >= sample / 4;
    }
}
