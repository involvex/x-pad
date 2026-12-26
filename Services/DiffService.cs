using System;
using System.Collections.Generic;
using System.Text;

namespace x_pad.Services;

public enum DiffLineKind
{
    Equal,
    Insert,
    Delete,
    Change
}

public sealed class DiffLine
{
    public DiffLineKind Kind { get; init; }
    public int? LeftNumber { get; init; }
    public int? RightNumber { get; init; }
    public string LeftText { get; init; } = "";
    public string RightText { get; init; } = "";

    public bool IsChange => Kind != DiffLineKind.Equal;

    public string LeftNumberDisplay => LeftNumber?.ToString() ?? "";
    public string RightNumberDisplay => RightNumber?.ToString() ?? "";

    public string KindGlyph => Kind switch
    {
        DiffLineKind.Insert => "+",
        DiffLineKind.Delete => "-",
        DiffLineKind.Change => "~",
        _ => " "
    };

    /// <summary>Semi-transparent row tint that stays readable on light and dark surfaces.</summary>
    public string RowBackground => Kind switch
    {
        DiffLineKind.Insert => "#4098C379",
        DiffLineKind.Delete => "#40E06C75",
        DiffLineKind.Change => "#40E5C07B",
        _ => "Transparent"
    };
}

public sealed class DiffResult
{
    public required IReadOnlyList<DiffLine> Lines { get; init; }
    public required string UnifiedText { get; init; }
    public int ChangeCount { get; init; }
    public bool Identical => ChangeCount == 0;
}

/// <summary>Line-level Myers diff used by the Compare window.</summary>
public static class DiffService
{
    public static bool ExceedsCompareLimit(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return false;
        return Encoding.UTF8.GetByteCount(text) > LargeFilePolicy.ThresholdBytes;
    }

    public static bool ExceedsCompareLimit(long byteLength) =>
        LargeFilePolicy.IsLarge(byteLength);

    public static string[] SplitLines(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return [];

        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');
        var parts = normalized.Split('\n');
        if (parts.Length > 0 && parts[^1].Length == 0)
            return parts[..^1];
        return parts;
    }

    public static DiffResult Compare(string? left, string? right, string leftTitle = "Left", string rightTitle = "Right")
    {
        left ??= "";
        right ??= "";
        if (ExceedsCompareLimit(left) || ExceedsCompareLimit(right))
            throw new InvalidOperationException("Compare skipped: a side is larger than 8 MB.");

        var a = SplitLines(left);
        var b = SplitLines(right);
        var edits = Myers(a, b);
        var lines = Align(a, b, edits);
        var changeCount = 0;
        foreach (var line in lines)
        {
            if (line.IsChange)
                changeCount++;
        }

        return new DiffResult
        {
            Lines = lines,
            UnifiedText = BuildUnified(leftTitle, rightTitle, lines),
            ChangeCount = changeCount
        };
    }

    private enum EditKind { Equal, Delete, Insert }

    private readonly record struct Edit(EditKind Kind, int LeftIndex, int RightIndex);

    private static List<Edit> Myers(string[] a, string[] b)
    {
        var n = a.Length;
        var m = b.Length;
        if (n == 0 && m == 0)
            return [];

        if (n == 0)
        {
            var onlyInserts = new List<Edit>(m);
            for (var j = 0; j < m; j++)
                onlyInserts.Add(new Edit(EditKind.Insert, -1, j));
            return onlyInserts;
        }

        if (m == 0)
        {
            var onlyDeletes = new List<Edit>(n);
            for (var i = 0; i < n; i++)
                onlyDeletes.Add(new Edit(EditKind.Delete, i, -1));
            return onlyDeletes;
        }

        var max = n + m;
        var offset = max;
        var v = new int[2 * max + 1];
        var trace = new List<int[]>(max + 1);

        var found = false;
        for (var d = 0; d <= max; d++)
        {
            var snapshot = new int[v.Length];
            Array.Copy(v, snapshot, v.Length);
            trace.Add(snapshot);

            for (var k = -d; k <= d; k += 2)
            {
                int x;
                if (k == -d || (k != d && v[offset + k - 1] < v[offset + k + 1]))
                    x = v[offset + k + 1];
                else
                    x = v[offset + k - 1] + 1;

                var y = x - k;
                while (x < n && y < m && string.Equals(a[x], b[y], StringComparison.Ordinal))
                {
                    x++;
                    y++;
                }

                v[offset + k] = x;
                if (x >= n && y >= m)
                {
                    found = true;
                    break;
                }
            }

            if (found)
                break;
        }

        return Backtrack(a, b, trace, offset);
    }

    private static List<Edit> Backtrack(string[] a, string[] b, List<int[]> trace, int offset)
    {
        var n = a.Length;
        var m = b.Length;
        var x = n;
        var y = m;
        var reversed = new List<Edit>();

        for (var d = trace.Count - 1; d >= 0; d--)
        {
            var v = trace[d];
            var k = x - y;
            int prevK;
            if (k == -d || (k != d && v[offset + k - 1] < v[offset + k + 1]))
                prevK = k + 1;
            else
                prevK = k - 1;

            var prevX = v[offset + prevK];
            var prevY = prevX - prevK;

            while (x > prevX && y > prevY)
            {
                reversed.Add(new Edit(EditKind.Equal, x - 1, y - 1));
                x--;
                y--;
            }

            if (d == 0)
                break;

            if (x == prevX)
            {
                reversed.Add(new Edit(EditKind.Insert, -1, y - 1));
                y--;
            }
            else
            {
                reversed.Add(new Edit(EditKind.Delete, x - 1, -1));
                x--;
            }
        }

        reversed.Reverse();
        return reversed;
    }

    private static List<DiffLine> Align(string[] a, string[] b, List<Edit> edits)
    {
        var lines = new List<DiffLine>();
        var i = 0;
        while (i < edits.Count)
        {
            var edit = edits[i];
            if (edit.Kind == EditKind.Equal)
            {
                lines.Add(new DiffLine
                {
                    Kind = DiffLineKind.Equal,
                    LeftNumber = edit.LeftIndex + 1,
                    RightNumber = edit.RightIndex + 1,
                    LeftText = a[edit.LeftIndex],
                    RightText = b[edit.RightIndex]
                });
                i++;
                continue;
            }

            var deletes = new List<Edit>();
            var inserts = new List<Edit>();
            while (i < edits.Count && edits[i].Kind != EditKind.Equal)
            {
                if (edits[i].Kind == EditKind.Delete)
                    deletes.Add(edits[i]);
                else
                    inserts.Add(edits[i]);
                i++;
            }

            var paired = Math.Min(deletes.Count, inserts.Count);
            for (var p = 0; p < paired; p++)
            {
                lines.Add(new DiffLine
                {
                    Kind = DiffLineKind.Change,
                    LeftNumber = deletes[p].LeftIndex + 1,
                    RightNumber = inserts[p].RightIndex + 1,
                    LeftText = a[deletes[p].LeftIndex],
                    RightText = b[inserts[p].RightIndex]
                });
            }

            for (var p = paired; p < deletes.Count; p++)
            {
                lines.Add(new DiffLine
                {
                    Kind = DiffLineKind.Delete,
                    LeftNumber = deletes[p].LeftIndex + 1,
                    LeftText = a[deletes[p].LeftIndex]
                });
            }

            for (var p = paired; p < inserts.Count; p++)
            {
                lines.Add(new DiffLine
                {
                    Kind = DiffLineKind.Insert,
                    RightNumber = inserts[p].RightIndex + 1,
                    RightText = b[inserts[p].RightIndex]
                });
            }
        }

        return lines;
    }

    private static string BuildUnified(string leftTitle, string rightTitle, IReadOnlyList<DiffLine> lines)
    {
        var sb = new StringBuilder();
        sb.Append("--- ").Append(leftTitle).Append('\n');
        sb.Append("+++ ").Append(rightTitle).Append('\n');

        foreach (var line in lines)
        {
            switch (line.Kind)
            {
                case DiffLineKind.Equal:
                    sb.Append(' ').Append(line.LeftText).Append('\n');
                    break;
                case DiffLineKind.Delete:
                    sb.Append('-').Append(line.LeftText).Append('\n');
                    break;
                case DiffLineKind.Insert:
                    sb.Append('+').Append(line.RightText).Append('\n');
                    break;
                case DiffLineKind.Change:
                    sb.Append('-').Append(line.LeftText).Append('\n');
                    sb.Append('+').Append(line.RightText).Append('\n');
                    break;
            }
        }

        return sb.ToString();
    }
}
