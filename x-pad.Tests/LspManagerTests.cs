using x_pad.Services;
using x_pad.Services.Lsp;

namespace x_pad.Tests;

public class LspManagerTests
{
    [Fact]
    public async Task GetClientAsync_returns_null_for_blank_or_plaintext()
    {
        using var tmp = new TempSettings();
        await using var manager = new LspManager(tmp.Settings);

        Assert.Null(await manager.GetClientAsync("", "file.cs"));
        Assert.Null(await manager.GetClientAsync("   ", "file.cs"));
        Assert.Null(await manager.GetClientAsync("plaintext", "file.txt"));
    }

    [Fact]
    public async Task GetClientAsync_returns_null_when_language_has_no_command()
    {
        using var tmp = new TempSettings();
        tmp.Settings.Current.LanguageServers.Clear();
        await using var manager = new LspManager(tmp.Settings);

        Assert.Null(await manager.GetClientAsync("csharp", Path.Combine(tmp.Root, "a.cs")));
    }

    [Fact]
    public async Task GetClientAsync_returns_null_when_server_cannot_start()
    {
        using var tmp = new TempSettings();
        tmp.Settings.Current.LanguageServers.Clear();
        tmp.Settings.Current.LanguageServers["csharp"] =
            "xpad-missing-language-server-" + Guid.NewGuid().ToString("N") + " --stdio";
        await using var manager = new LspManager(tmp.Settings);

        var client = await manager.GetClientAsync("csharp", Path.Combine(tmp.Root, "a.cs"));
        Assert.Null(client);
    }

    [Fact]
    public async Task GetClientAsync_uses_workspace_root_provider_without_throwing()
    {
        using var tmp = new TempSettings();
        tmp.Settings.Current.LanguageServers.Clear();
        tmp.Settings.Current.LanguageServers["csharp"] =
            "xpad-missing-language-server-" + Guid.NewGuid().ToString("N") + " --stdio";
        var root = tmp.Root;
        await using var manager = new LspManager(tmp.Settings, () => root);

        Assert.Null(await manager.GetClientAsync("csharp", Path.Combine(tmp.Root, "a.cs")));
    }

    [Fact]
    public async Task ResetAsync_and_dispose_are_safe_when_no_clients_started()
    {
        using var tmp = new TempSettings();
        var manager = new LspManager(tmp.Settings);
        await manager.ResetAsync();
        await manager.DisposeAsync();
    }

    [Fact]
    public async Task Event_handlers_can_subscribe_and_unsubscribe()
    {
        using var tmp = new TempSettings();
        await using var manager = new LspManager(tmp.Settings);
        Action<string, IReadOnlyList<LspDiagnostic>> diagnostics = (_, _) => { };
        Func<LspWorkspaceEdit, Task<bool>> apply = _ => Task.FromResult(false);
        manager.DiagnosticsReceived += diagnostics;
        manager.ApplyEditRequested += apply;
        manager.DiagnosticsReceived -= diagnostics;
        manager.ApplyEditRequested -= apply;
    }

    private sealed class TempSettings : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "xpad-lsp-mgr-" + Guid.NewGuid().ToString("N"));
        public SettingsService Settings { get; }

        public TempSettings()
        {
            Directory.CreateDirectory(Root);
            Settings = new SettingsService(Path.Combine(Root, "settings.json"));
        }

        public void Dispose()
        {
            try { Directory.Delete(Root, recursive: true); } catch { /* best-effort */ }
        }
    }
}
