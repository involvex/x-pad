using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using TextMateSharp.Internal.Themes.Reader;
using TextMateSharp.Themes;

namespace x_pad.Services;

/// <summary>
/// Loads TextMate XML <c>.tmTheme</c> files and VS Code / TextMate JSON themes
/// into an <see cref="IRawTheme"/> that AvaloniaEdit can apply.
/// </summary>
public static class TextMateThemeLoader
{
    public const int MaxThemeBytes = 2 * 1024 * 1024;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".tmTheme",
        ".json"
    };

    public static LoadedTheme Load(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new InvalidDataException("Theme path is empty.");

        var full = Path.GetFullPath(path);
        if (!File.Exists(full))
            throw new InvalidDataException("Theme file was not found.");

        var ext = Path.GetExtension(full);
        if (!AllowedExtensions.Contains(ext))
            throw new InvalidDataException("Theme files must be .tmTheme or .json.");

        var info = new FileInfo(full);
        if (info.Length <= 0)
            throw new InvalidDataException("Theme file is empty.");
        if (info.Length > MaxThemeBytes)
            throw new InvalidDataException("Theme file is larger than 2 MB.");

        var bytes = File.ReadAllBytes(full);
        var fallbackName = Path.GetFileNameWithoutExtension(full);
        if (BinaryPlist.IsBinary(bytes))
            return LoadText(BinaryPlist.ToJson(bytes), fallbackName);

        var text = File.ReadAllText(full);
        if (TextMateThemeJson.LooksLikeJsonObject(text))
        {
            try
            {
                return LoadText(TextMateThemeJson.FlattenFile(full), fallbackName);
            }
            catch (InvalidDataException)
            {
                // Fall back to the original file when include/semantic rewriting fails.
            }
            catch (Exception)
            {
                // Keep the editor usable if include IO or JSON rewrite fails.
            }
        }

        return LoadText(text, fallbackName);
    }

    /// <summary>
    /// JSON written into the imported-theme library. Flattens <c>include</c> files when possible
    /// so later loads do not depend on the original source directory.
    /// </summary>
    public static string ReadLibraryJson(string path)
    {
        var full = Path.GetFullPath(path);
        var bytes = File.ReadAllBytes(full);
        if (BinaryPlist.IsBinary(bytes))
            return BinaryPlist.ToJson(bytes);

        var text = File.ReadAllText(full);
        if (!TextMateThemeJson.LooksLikeJsonObject(text))
            return ConvertThemeTextToJson(text);

        try
        {
            return TextMateThemeJson.FlattenFile(full);
        }
        catch
        {
            try
            {
                return TextMateThemeJson.PrepareJson(text);
            }
            catch
            {
                return text;
            }
        }
    }

    internal static string ConvertThemeTextToJson(string text)
    {
        var trimmed = text.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
        return LooksLikeXml(trimmed) ? ConvertPlistXmlToJson(trimmed) : trimmed;
    }

    public static LoadedTheme LoadText(string text, string fallbackName)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new InvalidDataException("Theme file is empty.");

        var trimmed = text.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
        if (trimmed.StartsWith("bplist", StringComparison.Ordinal))
            throw new InvalidDataException("Binary .tmTheme files cannot be loaded as text. Import the original file.");

        IRawTheme raw;
        try
        {
            var json = LooksLikeXml(trimmed) ? ConvertPlistXmlToJson(trimmed) : PrepareJsonOrOriginal(trimmed);
            using var reader = new StreamReader(new MemoryStream(Encoding.UTF8.GetBytes(json)));
            raw = ThemeReader.ReadThemeSync(reader);
        }
        catch (InvalidDataException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new InvalidDataException("Theme file could not be parsed.", ex);
        }

        if (raw == null)
            throw new InvalidDataException("Theme file could not be parsed.");

        if (!HasColorRules(raw))
            throw new InvalidDataException("Theme file has no settings or token colors.");

        var name = raw.GetName();
        if (string.IsNullOrWhiteSpace(name))
            name = string.IsNullOrWhiteSpace(fallbackName) ? "Imported theme" : fallbackName.Trim();

        var (background, foreground) = ExtractSurface(raw);
        var isDark = RelativeLuminance(background) < 0.5;
        if (string.IsNullOrWhiteSpace(foreground))
            foreground = isDark ? "#D4D4D4" : "#1E1E1E";

        return new LoadedTheme
        {
            Name = name.Trim(),
            RawTheme = raw,
            BackgroundHex = background,
            ForegroundHex = foreground,
            IsDark = isDark
        };
    }

    public static bool RelativeIsDark(string backgroundHex) => RelativeLuminance(backgroundHex) < 0.5;

    internal static bool IsBinaryThemeFile(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            Span<byte> header = stackalloc byte[8];
            var read = stream.Read(header);
            return BinaryPlist.IsBinary(header[..read]);
        }
        catch
        {
            return false;
        }
    }

    private static string PrepareJsonOrOriginal(string json)
    {
        if (!TextMateThemeJson.LooksLikeJsonObject(json))
            return json;

        try
        {
            return TextMateThemeJson.PrepareJson(json);
        }
        catch
        {
            return json;
        }
    }

    private static bool LooksLikeXml(string text) =>
        text.StartsWith('<');

    private static bool HasColorRules(IRawTheme raw)
    {
        var settings = raw.GetSettings();
        if (settings is { Count: > 0 })
            return true;
        var tokens = raw.GetTokenColors();
        return tokens is { Count: > 0 };
    }

    private static (string Background, string Foreground) ExtractSurface(IRawTheme raw)
    {
        string? background = null;
        string? foreground = null;

        var gui = raw.GetGuiColors();
        if (gui != null)
        {
            foreach (var pair in gui)
            {
                if (pair.Value is not string color)
                    continue;
                if (background == null &&
                    (string.Equals(pair.Key, "editor.background", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(pair.Key, "background", StringComparison.OrdinalIgnoreCase)))
                    background = color;
                if (foreground == null &&
                    (string.Equals(pair.Key, "editor.foreground", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(pair.Key, "foreground", StringComparison.OrdinalIgnoreCase)))
                    foreground = color;
            }
        }

        if (background == null || foreground == null)
        {
            foreach (var entry in EnumerateSettings(raw))
            {
                var scope = entry.GetScope();
                if (!IsGlobalScope(scope))
                    continue;
                var setting = entry.GetSetting();
                if (setting == null)
                    continue;
                background ??= setting.GetBackground();
                foreground ??= setting.GetForeground();
                if (background != null && foreground != null)
                    break;
            }
        }

        background = NormalizeHex(background) ?? "#1E1E1E";
        foreground = NormalizeHex(foreground);
        return (background, foreground ?? "");
    }

    private static IEnumerable<IRawThemeSetting> EnumerateSettings(IRawTheme raw)
    {
        var settings = raw.GetSettings();
        if (settings != null)
        {
            foreach (var item in settings)
                yield return item;
        }

        var tokens = raw.GetTokenColors();
        if (tokens != null)
        {
            foreach (var item in tokens)
                yield return item;
        }
    }

    private static bool IsGlobalScope(object? scope)
    {
        if (scope == null)
            return true;
        if (scope is string s)
            return string.IsNullOrWhiteSpace(s);
        if (scope is ICollection collection)
            return collection.Count == 0;
        return false;
    }

    private static string? NormalizeHex(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var hex = value.Trim();
        if (!hex.StartsWith('#'))
            hex = "#" + hex;

        if (hex.Length is not (4 or 7 or 9))
            return null;

        for (var i = 1; i < hex.Length; i++)
        {
            if (!Uri.IsHexDigit(hex[i]))
                return null;
        }

        if (hex.Length == 4)
        {
            hex = "#" + hex[1] + hex[1] + hex[2] + hex[2] + hex[3] + hex[3];
        }
        else if (hex.Length == 9)
        {
            hex = hex[..7];
        }

        return hex.ToUpperInvariant();
    }

    internal static double RelativeLuminance(string hex)
    {
        var normalized = NormalizeHex(hex) ?? "#000000";
        var r = ParseChannel(normalized, 1);
        var g = ParseChannel(normalized, 3);
        var b = ParseChannel(normalized, 5);
        return 0.2126 * Linearize(r) + 0.7152 * Linearize(g) + 0.0722 * Linearize(b);
    }

    private static double ParseChannel(string hex, int start)
    {
        var value = int.Parse(hex.AsSpan(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return value / 255.0;
    }

    private static double Linearize(double channel) =>
        channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);

    private static string ConvertPlistXmlToJson(string xml)
    {
        XDocument doc;
        try
        {
            doc = XDocument.Parse(xml, LoadOptions.None);
        }
        catch (Exception ex)
        {
            throw new InvalidDataException("Theme plist XML could not be parsed.", ex);
        }

        var root = doc.Root;
        if (root == null || !string.Equals(root.Name.LocalName, "plist", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Theme file is not a plist.");

        var value = root.Elements().FirstOrDefault()
            ?? throw new InvalidDataException("Theme plist is empty.");
        var parsed = ParsePlistValue(value);
        return JsonSerializer.Serialize(parsed);
    }

    private static object? ParsePlistValue(XElement element)
    {
        switch (element.Name.LocalName)
        {
            case "dict":
                return ParsePlistDict(element);
            case "array":
                return element.Elements().Select(ParsePlistValue).ToList();
            case "string":
            case "data":
            case "date":
                return element.Value;
            case "integer":
                return long.TryParse(element.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i)
                    ? i
                    : element.Value;
            case "real":
                return double.TryParse(element.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)
                    ? d
                    : element.Value;
            case "true":
                return true;
            case "false":
                return false;
            default:
                throw new InvalidDataException($"Unsupported plist value '{element.Name.LocalName}'.");
        }
    }

    private static Dictionary<string, object?> ParsePlistDict(XElement dict)
    {
        var map = new Dictionary<string, object?>(StringComparer.Ordinal);
        string? pendingKey = null;
        foreach (var child in dict.Elements())
        {
            if (string.Equals(child.Name.LocalName, "key", StringComparison.OrdinalIgnoreCase))
            {
                pendingKey = child.Value;
                continue;
            }

            if (pendingKey == null)
                throw new InvalidDataException("Theme plist dict is missing a key.");

            map[pendingKey] = ParsePlistValue(child);
            pendingKey = null;
        }

        return map;
    }
}
