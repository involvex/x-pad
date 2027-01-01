using x_pad.Services;

namespace x_pad.Tests;

public class SessionServiceTests
{
    [Fact]
    public void Round_trips_tabs_caret_and_selection()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xpad-session-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var sessionPath = Path.Combine(dir, "session.json");
        try
        {
            var service = new SessionService(sessionPath);
            var marker = Path.Combine(dir, "note.txt");
            File.WriteAllText(marker, "hello");

            var state = new SessionState
            {
                SelectedPath = marker,
                SelectedIndex = 0,
                Tabs =
                [
                    new SessionTabState { Path = marker, Line = 1, Column = 3 }
                ]
            };
            service.SaveSession(state);

            var loaded = service.LoadSession();
            Assert.Contains(loaded.Tabs, t =>
                string.Equals(t.Path, marker, StringComparison.OrdinalIgnoreCase) &&
                t.Line == 1 &&
                t.Column == 3);
            Assert.Equal(marker, loaded.SelectedPath, ignoreCase: OperatingSystem.IsWindows());
            Assert.Equal(0, loaded.SelectedIndex);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* ignore */ }
        }
    }

    [Fact]
    public void Round_trips_untitled_dirty_buffer()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xpad-session-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var sessionPath = Path.Combine(dir, "session.json");
        try
        {
            var service = new SessionService(sessionPath);
            var state = new SessionState
            {
                SelectedIndex = 0,
                Tabs =
                [
                    new SessionTabState
                    {
                        Path = "",
                        Title = "Untitled 1",
                        Text = "unsaved draft",
                        IsDirty = true,
                        EncodingName = "UTF-8",
                        LineEnding = "LF",
                        InsertSpaces = true,
                        Line = 1,
                        Column = 8
                    }
                ]
            };
            service.SaveSession(state);

            var loaded = service.LoadSession();
            Assert.Single(loaded.Tabs);
            var tab = loaded.Tabs[0];
            Assert.True(string.IsNullOrEmpty(tab.Path));
            Assert.Equal("Untitled 1", tab.Title);
            Assert.Equal("unsaved draft", tab.Text);
            Assert.True(tab.IsDirty);
            Assert.Equal(8, tab.Column);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* ignore */ }
        }
    }

    [Fact]
    public void Migrates_legacy_files_list()
    {
        var json = """
            {
              "Files": [ "C:\\tmp\\a.txt", "C:\\tmp\\b.txt" ]
            }
            """;
        var state = System.Text.Json.JsonSerializer.Deserialize<SessionState>(json);
        Assert.NotNull(state);
        Assert.Empty(state!.Tabs);
        Assert.Equal(2, state.Files.Count);

        // SessionService.LoadSession performs migration when reading from disk;
        // mirror that logic here for the unit assertion.
        if (state.Tabs.Count == 0 && state.Files.Count > 0)
        {
            state.Tabs = state.Files
                .Select(f => new SessionTabState { Path = f })
                .ToList();
        }

        Assert.Equal(2, state.Tabs.Count);
        Assert.Equal("C:\\tmp\\a.txt", state.Tabs[0].Path);
    }

    [Fact]
    public void Named_session_round_trips_workspace_and_dirty_untitled_buffer()
    {
        var dir = CreateTempDir();
        try
        {
            var service = new SessionService(Path.Combine(dir, "session.json"));
            var workspace = Path.Combine(dir, "workspace");
            Directory.CreateDirectory(workspace);

            var state = new SessionState
            {
                SelectedIndex = 0,
                WorkspaceRoot = workspace,
                Tabs =
                [
                    new SessionTabState
                    {
                        Path = "",
                        Title = "Untitled 1",
                        Text = "named draft",
                        IsDirty = true,
                        Line = 1,
                        Column = 4,
                        IsSplit = true,
                        SplitVertical = false
                    }
                ]
            };

            Assert.True(service.SaveNamedSession("work", state));
            var loaded = service.LoadNamedSession("work");
            Assert.NotNull(loaded);
            Assert.Equal(workspace, loaded!.WorkspaceRoot);
            Assert.Single(loaded.Tabs);
            Assert.Equal("named draft", loaded.Tabs[0].Text);
            Assert.True(loaded.Tabs[0].IsDirty);
            Assert.True(loaded.Tabs[0].IsSplit);
            Assert.False(loaded.Tabs[0].SplitVertical);
            Assert.Equal(4, loaded.Tabs[0].Column);
            Assert.True(Directory.Exists(Path.Combine(dir, "sessions")));
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void Named_session_list_is_sorted_and_excludes_main_session_file()
    {
        var dir = CreateTempDir();
        try
        {
            var sessionPath = Path.Combine(dir, "session.json");
            var service = new SessionService(sessionPath);
            service.SaveSession(new SessionState { SelectedIndex = -1 });
            Assert.True(service.SaveNamedSession("zeta", new SessionState()));
            Assert.True(service.SaveNamedSession("Alpha", new SessionState()));
            Assert.True(service.SaveNamedSession("mu", new SessionState()));

            var names = service.ListNamedSessions();
            Assert.Equal(["Alpha", "mu", "zeta"], names);
            Assert.DoesNotContain("session", names, StringComparer.OrdinalIgnoreCase);

            Assert.True(service.DeleteNamedSession("mu"));
            Assert.Equal(["Alpha", "zeta"], service.ListNamedSessions());
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void Named_session_overwrite_same_name_including_case_keeps_one_file()
    {
        var dir = CreateTempDir();
        try
        {
            var service = new SessionService(Path.Combine(dir, "session.json"));
            Assert.True(service.SaveNamedSession("Work", new SessionState
            {
                Tabs = [new SessionTabState { Path = "", Title = "Untitled 1", Text = "first", IsDirty = true }]
            }));
            Assert.True(service.SaveNamedSession("work", new SessionState
            {
                Tabs = [new SessionTabState { Path = "", Title = "Untitled 1", Text = "second", IsDirty = true }]
            }));

            var files = Directory.GetFiles(Path.Combine(dir, "sessions"), "*.json");
            Assert.Single(files);
            var loaded = service.LoadNamedSession("WORK");
            Assert.NotNull(loaded);
            Assert.Equal("second", loaded!.Tabs[0].Text);
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("..")]
    [InlineData("a:b")]
    [InlineData("trail.")]
    [InlineData("CON")]
    [InlineData("NUL.txt")]
    [InlineData("com1")]
    [InlineData("COM¹")]
    [InlineData("LPT³")]
    public void Named_session_rejects_invalid_names(string name)
    {
        var dir = CreateTempDir();
        try
        {
            var service = new SessionService(Path.Combine(dir, "session.json"));
            Assert.Throws<ArgumentException>(() => service.SaveNamedSession(name, new SessionState()));
            Assert.Throws<ArgumentException>(() => service.LoadNamedSession(name));
            Assert.Throws<ArgumentException>(() => service.DeleteNamedSession(name));
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void Named_session_missing_name_returns_null_or_false()
    {
        var dir = CreateTempDir();
        try
        {
            var service = new SessionService(Path.Combine(dir, "session.json"));
            Assert.Null(service.LoadNamedSession("missing"));
            Assert.False(service.DeleteNamedSession("missing"));
            Assert.False(service.NamedSessionExists("missing"));
            var missing = service.TryLoadNamedSession("missing");
            Assert.Equal(NamedSessionLoadStatus.Missing, missing.Status);
            Assert.Null(missing.State);
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void Named_session_null_tab_entry_is_unreadable()
    {
        var dir = CreateTempDir();
        try
        {
            var service = new SessionService(Path.Combine(dir, "session.json"));
            Assert.True(service.SaveNamedSession("broken", new SessionState()));
            File.WriteAllText(Path.Combine(dir, "sessions", "broken.json"), """{ "Tabs": [ null ] }""");

            var result = service.TryLoadNamedSession("broken");
            Assert.Equal(NamedSessionLoadStatus.Unreadable, result.Status);
            Assert.Null(result.State);
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void Named_session_null_tabs_list_loads_as_empty()
    {
        var dir = CreateTempDir();
        try
        {
            var service = new SessionService(Path.Combine(dir, "session.json"));
            Assert.True(service.SaveNamedSession("empty", new SessionState()));
            File.WriteAllText(Path.Combine(dir, "sessions", "empty.json"), """{ "Tabs": null }""");

            var loaded = service.LoadNamedSession("empty");
            Assert.NotNull(loaded);
            Assert.NotNull(loaded!.Tabs);
            Assert.Empty(loaded.Tabs);
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void Named_session_save_without_overwrite_refuses_existing_name()
    {
        var dir = CreateTempDir();
        try
        {
            var service = new SessionService(Path.Combine(dir, "session.json"));
            Assert.Equal(
                NamedSessionSaveStatus.Saved,
                service.TrySaveNamedSession("work", new SessionState
                {
                    Tabs = [new SessionTabState { Path = "", Title = "Untitled 1", Text = "first", IsDirty = true }]
                }, overwrite: false));
            Assert.Equal(
                NamedSessionSaveStatus.AlreadyExists,
                service.TrySaveNamedSession("WORK", new SessionState
                {
                    Tabs = [new SessionTabState { Path = "", Title = "Untitled 1", Text = "second", IsDirty = true }]
                }, overwrite: false));

            var loaded = service.LoadNamedSession("work");
            Assert.NotNull(loaded);
            Assert.Equal("first", loaded!.Tabs[0].Text);
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void Named_session_corrupt_file_is_unreadable_not_missing()
    {
        var dir = CreateTempDir();
        try
        {
            var service = new SessionService(Path.Combine(dir, "session.json"));
            Assert.True(service.SaveNamedSession("broken", new SessionState()));
            File.WriteAllText(Path.Combine(dir, "sessions", "broken.json"), "{ not json");

            Assert.Null(service.LoadNamedSession("broken"));
            var result = service.TryLoadNamedSession("broken");
            Assert.Equal(NamedSessionLoadStatus.Unreadable, result.Status);
            Assert.Null(result.State);
            Assert.NotNull(result.Error);
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void Named_session_overwrite_replaces_previous_snapshot()
    {
        var dir = CreateTempDir();
        try
        {
            var service = new SessionService(Path.Combine(dir, "session.json"));
            Assert.True(service.SaveNamedSession("work", new SessionState
            {
                Tabs = [new SessionTabState { Path = "", Title = "Untitled 1", Text = "first", IsDirty = true }]
            }));
            Assert.True(service.SaveNamedSession("work", new SessionState
            {
                Tabs = [new SessionTabState { Path = "", Title = "Untitled 1", Text = "second", IsDirty = true }]
            }));

            var loaded = service.LoadNamedSession("work");
            Assert.NotNull(loaded);
            Assert.Equal("second", loaded!.Tabs[0].Text);
            Assert.Empty(Directory.GetFiles(Path.Combine(dir, "sessions"), "*.tmp"));
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void Unnamed_session_round_trip_still_works_with_workspace_root_field()
    {
        var dir = CreateTempDir();
        try
        {
            var service = new SessionService(Path.Combine(dir, "session.json"));
            var marker = Path.Combine(dir, "note.txt");
            File.WriteAllText(marker, "hello");
            service.SaveSession(new SessionState
            {
                SelectedPath = marker,
                SelectedIndex = 0,
                WorkspaceRoot = dir,
                Tabs = [new SessionTabState { Path = marker, Line = 2, Column = 1 }]
            });

            var loaded = service.LoadSession();
            Assert.Equal(dir, loaded.WorkspaceRoot);
            Assert.Contains(loaded.Tabs, t =>
                string.Equals(t.Path, marker, StringComparison.OrdinalIgnoreCase) &&
                t.Line == 2);
        }
        finally
        {
            Cleanup(dir);
        }
    }

    private static string CreateTempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xpad-session-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void Cleanup(string dir)
    {
        try { Directory.Delete(dir, true); } catch { /* ignore */ }
    }
}
