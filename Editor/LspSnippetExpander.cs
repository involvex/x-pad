using System.Collections.Generic;
using System.Text;

namespace x_pad.Editor;

/// <summary>Bounded LSP snippet expand: flatten placeholders and select the first tab stop.</summary>
public readonly record struct LspSnippetExpansion(string Text, int SelectionStart, int SelectionLength);

public static class LspSnippetExpander
{
    public static LspSnippetExpansion Expand(string? snippet)
    {
        if (string.IsNullOrEmpty(snippet))
            return new LspSnippetExpansion("", 0, 0);

        var output = new StringBuilder();
        var placeholders = new List<Placeholder>();
        Parse(snippet, output, placeholders);
        var text = output.ToString();

        Placeholder? first = null;
        foreach (var placeholder in placeholders)
        {
            if (placeholder.Index <= 0)
                continue;
            if (first == null || placeholder.Index < first.Value.Index ||
                (placeholder.Index == first.Value.Index && placeholder.Start < first.Value.Start))
                first = placeholder;
        }

        if (first != null)
            return new LspSnippetExpansion(text, first.Value.Start, first.Value.Length);

        foreach (var placeholder in placeholders)
        {
            if (placeholder.Index == 0)
                return new LspSnippetExpansion(text, placeholder.Start, 0);
        }

        return new LspSnippetExpansion(text, text.Length, 0);
    }

    private readonly record struct Placeholder(int Index, int Start, int Length);

    private static void Parse(string snippet, StringBuilder output, List<Placeholder> placeholders)
    {
        var i = 0;
        while (i < snippet.Length)
        {
            var c = snippet[i];
            if (c == '\\' && i + 1 < snippet.Length)
            {
                output.Append(snippet[i + 1]);
                i += 2;
                continue;
            }

            if (c != '$')
            {
                output.Append(c);
                i++;
                continue;
            }

            if (i + 1 >= snippet.Length)
            {
                output.Append('$');
                break;
            }

            var next = snippet[i + 1];
            if (next is '$' or '}' or '\\')
            {
                output.Append(next);
                i += 2;
                continue;
            }

            if (char.IsDigit(next))
            {
                var index = ReadIndex(snippet, ref i);
                placeholders.Add(new Placeholder(index, output.Length, 0));
                continue;
            }

            if (next == '{')
            {
                i += 2;
                ParseBraced(snippet, ref i, output, placeholders);
                continue;
            }

            // Variables such as $TM_SELECTED_TEXT are dropped in this bounded expander.
            if (char.IsLetter(next) || next == '_')
            {
                i += 2;
                while (i < snippet.Length && (char.IsLetterOrDigit(snippet[i]) || snippet[i] == '_'))
                    i++;
                continue;
            }

            output.Append('$');
            i++;
        }
    }

    private static void ParseBraced(
        string snippet,
        ref int i,
        StringBuilder output,
        List<Placeholder> placeholders)
    {
        if (i >= snippet.Length || !char.IsDigit(snippet[i]))
        {
            SkipToClose(snippet, ref i);
            return;
        }

        var index = ReadIndex(snippet, ref i);
        string? inner = null;
        if (i < snippet.Length && snippet[i] == ':')
        {
            i++;
            inner = ReadUntilClose(snippet, ref i);
        }
        else if (i < snippet.Length && snippet[i] == '|')
        {
            i++;
            inner = ReadFirstChoice(snippet, ref i);
        }
        else
        {
            SkipToClose(snippet, ref i);
        }

        var start = output.Length;
        if (!string.IsNullOrEmpty(inner))
            Parse(inner, output, placeholders);
        placeholders.Add(new Placeholder(index, start, output.Length - start));
    }

    private static int ReadIndex(string snippet, ref int i)
    {
        if (snippet[i] == '$')
            i++;

        var start = i;
        while (i < snippet.Length && char.IsDigit(snippet[i]))
            i++;
        return int.TryParse(snippet.AsSpan(start, i - start), out var index) ? index : 0;
    }

    private static string ReadUntilClose(string snippet, ref int i)
    {
        var start = i;
        var depth = 1;
        while (i < snippet.Length)
        {
            var c = snippet[i];
            if (c == '\\' && i + 1 < snippet.Length)
            {
                i += 2;
                continue;
            }

            if (c == '{')
                depth++;
            else if (c == '}')
            {
                depth--;
                if (depth == 0)
                {
                    var text = snippet[start..i];
                    i++;
                    return text;
                }
            }

            i++;
        }

        return snippet[start..];
    }

    private static string ReadFirstChoice(string snippet, ref int i)
    {
        var start = i;
        while (i < snippet.Length && snippet[i] is not (',' or '|'))
            i++;
        var choice = snippet[start..i];
        while (i < snippet.Length && snippet[i] != '}')
            i++;
        if (i < snippet.Length && snippet[i] == '}')
            i++;
        return choice;
    }

    private static void SkipToClose(string snippet, ref int i)
    {
        var depth = 1;
        while (i < snippet.Length && depth > 0)
        {
            if (snippet[i] == '{')
                depth++;
            else if (snippet[i] == '}')
                depth--;
            i++;
        }
    }
}
