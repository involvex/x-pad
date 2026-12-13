using x_pad.Services;
using x_pad.Services.Lsp;

namespace x_pad.Tests;

public class ProblemsDiagnosticsStoreTests
{
    [Fact]
    public void SetDiagnostics_empty_list_removes_uri()
    {
        var store = new ProblemsDiagnosticsStore();
        store.SetDiagnostics("file:///C:/a.cs",
        [
            new LspDiagnostic
            {
                Message = "x",
                Severity = 1,
                Range = new LspRange
                {
                    Start = new LspPosition { Line = 0, Character = 0 },
                    End = new LspPosition { Line = 0, Character = 1 }
                }
            }
        ]);
        Assert.Single(store.BuildEntries());

        store.SetDiagnostics("file:///C:/a.cs", []);
        Assert.Empty(store.BuildEntries());
    }

    [Fact]
    public void BuildEntries_filters_by_max_severity()
    {
        var store = new ProblemsDiagnosticsStore();
        store.SetDiagnostics("file:///C:/src/a.cs",
        [
            Diag(1, "err", 0),
            Diag(2, "warn", 1),
            Diag(3, "info", 2),
            Diag(4, "hint", 3)
        ]);

        Assert.Equal(4, store.BuildEntries().Count);
        Assert.Single(store.BuildEntries(maxSeverity: 1));
        Assert.Equal(2, store.BuildEntries(maxSeverity: 2).Count);
        Assert.Equal(3, store.BuildEntries(maxSeverity: 3).Count);
    }

    [Fact]
    public void BuildEntries_orders_by_severity_then_file_then_line()
    {
        var store = new ProblemsDiagnosticsStore();
        store.SetDiagnostics("file:///C:/z.cs", [Diag(2, "w", 5)]);
        store.SetDiagnostics("file:///C:/a.cs", [Diag(1, "e", 2), Diag(1, "e2", 1)]);

        var entries = store.BuildEntries();
        Assert.Equal(3, entries.Count);
        Assert.Equal(1, entries[0].Severity);
        Assert.Equal(1, entries[0].Line);
        Assert.Equal(1, entries[1].Severity);
        Assert.Equal(2, entries[1].Line);
        Assert.Equal(2, entries[2].Severity);
    }

    [Fact]
    public void DisplayLine_includes_severity_file_and_message()
    {
        var entry = new ProblemEntry(
            Uri: "file:///C:/a.cs",
            FilePath: @"C:\a.cs",
            FileName: "a.cs",
            Severity: 2,
            Line: 9,
            Character: 0,
            EndLine: 9,
            EndCharacter: 3,
            Message: "unused",
            Source: "tsc");

        Assert.Contains("Warning", entry.DisplayLine, StringComparison.Ordinal);
        Assert.Contains("a.cs:10", entry.DisplayLine, StringComparison.Ordinal);
        Assert.Contains("unused", entry.DisplayLine, StringComparison.Ordinal);
    }

    private static LspDiagnostic Diag(int severity, string message, int line) => new()
    {
        Severity = severity,
        Message = message,
        Range = new LspRange
        {
            Start = new LspPosition { Line = line, Character = 0 },
            End = new LspPosition { Line = line, Character = 1 }
        }
    };
}
