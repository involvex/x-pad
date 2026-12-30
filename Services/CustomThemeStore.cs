using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace x_pad.Services;

public sealed class CustomThemeInfo
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Path { get; init; }
}

/// <summary>
/// Persistent imported-theme library under <see cref="AppPaths.ThemesDirectory"/>.
/// </summary>
public sealed class CustomThemeStore
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".tmTheme",
        ".json"
    };

    public CustomThemeStore(string? themesDirectory = null)
    {
        DirectoryPath = string.IsNullOrWhiteSpace(themesDirectory)
            ? AppPaths.ThemesDirectory
            : Path.GetFullPath(themesDirectory);
    }

    public string DirectoryPath { get; }

    public IReadOnlyList<CustomThemeInfo> List()
    {
        if (!Directory.Exists(DirectoryPath))
            return [];

        var items = new List<CustomThemeInfo>();
        foreach (var path in Directory.EnumerateFiles(DirectoryPath))
        {
            var ext = Path.GetExtension(path);
            if (!AllowedExtensions.Contains(ext))
                continue;

            var id = Path.GetFileNameWithoutExtension(path);
            if (!IsSafeId(id))
                continue;

            try
            {
                var loaded = TextMateThemeLoader.Load(path);
                items.Add(new CustomThemeInfo
                {
                    Id = id,
                    Name = loaded.Name,
                    Path = path
                });
            }
            catch
            {
                // Skip corrupt or unreadable files so one bad theme cannot hide the rest.
            }
        }

        return items
            .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public string Import(string sourcePath)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
            throw new InvalidDataException("Theme file was not found.");

        var loaded = TextMateThemeLoader.Load(sourcePath);
        Directory.CreateDirectory(DirectoryPath);

        var ext = Path.GetExtension(sourcePath);
        if (!AllowedExtensions.Contains(ext))
            throw new InvalidDataException("Theme files must be .tmTheme or .json.");

        var baseId = SanitizeId(Path.GetFileNameWithoutExtension(sourcePath));
        if (string.IsNullOrWhiteSpace(baseId))
            baseId = SanitizeId(loaded.Name);
        if (string.IsNullOrWhiteSpace(baseId))
            baseId = "theme";

        var id = AllocateId(baseId);
        if (string.Equals(ext, ".json", StringComparison.OrdinalIgnoreCase))
        {
            var destJson = Path.Combine(DirectoryPath, id + ".json");
            File.WriteAllText(destJson, TextMateThemeLoader.ReadLibraryJson(sourcePath));
            return id;
        }

        var dest = Path.Combine(DirectoryPath, id + ext.ToLowerInvariant());
        File.Copy(sourcePath, dest, overwrite: false);
        return id;
    }

    public void Delete(string id)
    {
        var path = Resolve(id);
        if (path == null)
            return;
        File.Delete(path);
    }

    public string? Resolve(string id)
    {
        if (!IsSafeId(id) || !Directory.Exists(DirectoryPath))
            return null;

        foreach (var ext in AllowedExtensions)
        {
            var candidate = Path.Combine(DirectoryPath, id + ext);
            if (File.Exists(candidate))
                return candidate;

            // Windows is case-insensitive; still scan for mixed-case extensions.
        }

        foreach (var path in Directory.EnumerateFiles(DirectoryPath))
        {
            if (!AllowedExtensions.Contains(Path.GetExtension(path)))
                continue;
            if (string.Equals(Path.GetFileNameWithoutExtension(path), id, StringComparison.OrdinalIgnoreCase))
                return path;
        }

        return null;
    }

    public LoadedTheme? TryLoad(string id)
    {
        var path = Resolve(id);
        if (path == null)
            return null;

        try
        {
            return TextMateThemeLoader.Load(path);
        }
        catch
        {
            return null;
        }
    }

    public static string SanitizeId(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "";

        var fileName = Path.GetFileNameWithoutExtension(Path.GetFileName(name.Trim()));
        var invalid = Path.GetInvalidFileNameChars();
        var chars = fileName
            .Where(c => Array.IndexOf(invalid, c) < 0 && c != '/' && c != '\\')
            .ToArray();
        var cleaned = new string(chars).Trim().Trim('.');
        if (cleaned is "." or ".." || cleaned.Contains("..", StringComparison.Ordinal))
            return "";
        if (cleaned.Length > 80)
            cleaned = cleaned[..80].Trim();
        return cleaned;
    }

    public static bool IsSafeId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return false;
        if (!string.Equals(id, Path.GetFileName(id), StringComparison.Ordinal))
            return false;
        if (id is "." or ".." || id.Contains("..", StringComparison.Ordinal))
            return false;
        if (id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return false;
        return true;
    }

    private string AllocateId(string baseId)
    {
        if (Resolve(baseId) == null)
            return baseId;

        for (var n = 2; n < 1000; n++)
        {
            var candidate = baseId + "-" + n;
            if (Resolve(candidate) == null)
                return candidate;
        }

        return baseId + "-" + Guid.NewGuid().ToString("N")[..8];
    }
}
