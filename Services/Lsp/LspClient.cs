using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace x_pad.Services.Lsp;

/// <summary>
/// Minimal Content-Length framed LSP client (stdio). Optional — missing servers are ignored.
/// </summary>
public sealed class LspClient : IAsyncDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    private readonly Process _process;
    private readonly Stream _stdin;
    private readonly Stream _stdout;
    private readonly ConcurrentDictionary<int, TaskCompletionSource<JsonNode?>> _pending = new();
    private readonly CancellationTokenSource _cts = new();
    private int _nextId = 1;
    private bool _initialized;
    private bool _supportsIncrementalSync;
    private bool _supportsCodeActionResolve;
    private bool _supportsRename;
    private bool _supportsPrepareRename;
    private bool _supportsWorkspaceSymbol;
    private bool _supportsWorkspaceSymbolResolve;
    private bool _supportsDocumentFormatting;
    private bool _supportsCompletionResolve;
    private bool _supportsFoldingRange;
    private bool _supportsDocumentHighlight;
    private bool _supportsSelectionRange;
    private readonly string _rootUri;
    private int _applyEditInFlight;
    private TaskCompletionSource _applyEditsIdle = NewIdleTcs();

    /// <summary>True when the server advertised incremental <c>textDocumentSync</c>.</summary>
    public bool SupportsIncrementalSync => _supportsIncrementalSync;

    /// <summary>True when the server advertised <c>codeActionProvider.resolveProvider</c>.</summary>
    public bool SupportsCodeActionResolve => _supportsCodeActionResolve;

    /// <summary>True when the server advertised <c>renameProvider</c>.</summary>
    public bool SupportsRename => _supportsRename;

    /// <summary>True when the server advertised <c>renameProvider.prepareProvider</c>.</summary>
    public bool SupportsPrepareRename => _supportsPrepareRename;

    /// <summary>True when the server advertised <c>workspaceSymbolProvider</c>.</summary>
    public bool SupportsWorkspaceSymbol => _supportsWorkspaceSymbol;

    /// <summary>True when the server advertised <c>workspaceSymbolProvider.resolveProvider</c>.</summary>
    public bool SupportsWorkspaceSymbolResolve => _supportsWorkspaceSymbolResolve;

    /// <summary>True when the server advertised <c>documentFormattingProvider</c>.</summary>
    public bool SupportsDocumentFormatting => _supportsDocumentFormatting;

    /// <summary>True when the server advertised <c>completionProvider.resolveProvider</c>.</summary>
    public bool SupportsCompletionResolve => _supportsCompletionResolve;

    /// <summary>True when the server advertised <c>foldingRangeProvider</c>.</summary>
    public bool SupportsFoldingRange => _supportsFoldingRange;

    /// <summary>True when the server advertised <c>documentHighlightProvider</c>.</summary>
    public bool SupportsDocumentHighlight => _supportsDocumentHighlight;

    /// <summary>True when the server advertised <c>selectionRangeProvider</c>.</summary>
    public bool SupportsSelectionRange => _supportsSelectionRange;

    public event Action<string, IReadOnlyList<LspDiagnostic>>? DiagnosticsReceived;

    /// <summary>
    /// Invoked for server <c>workspace/applyEdit</c> requests. Return true when the edit applied.
    /// </summary>
    public event Func<LspWorkspaceEdit, Task<bool>>? ApplyEditRequested;

    private static TaskCompletionSource NewIdleTcs() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private LspClient(Process process, string rootUri)
    {
        _process = process;
        _stdin = process.StandardInput.BaseStream;
        _stdout = process.StandardOutput.BaseStream;
        _rootUri = rootUri;
        _ = ReadLoopAsync(_cts.Token);
    }

    public static async Task<LspClient?> TryStartAsync(string commandLine, string workspacePath)
    {
        try
        {
            var parts = SplitCommand(commandLine);
            if (parts.Count == 0)
                return null;

            var psi = new ProcessStartInfo
            {
                FileName = parts[0],
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = workspacePath
            };
            foreach (var arg in parts.Skip(1))
                psi.ArgumentList.Add(arg);

            var process = Process.Start(psi);
            if (process == null)
                return null;

            var rootUri = new Uri(Path.GetFullPath(workspacePath) + Path.DirectorySeparatorChar).AbsoluteUri;
            var client = new LspClient(process, rootUri);
            await client.InitializeAsync();
            return client;
        }
        catch
        {
            return null;
        }
    }

    private async Task InitializeAsync()
    {
        var init = new JsonObject
        {
            ["processId"] = Environment.ProcessId,
            ["rootUri"] = _rootUri,
            ["capabilities"] = new JsonObject
            {
                ["textDocument"] = new JsonObject
                {
                    ["completion"] = new JsonObject
                    {
                        ["contextSupport"] = true,
                        ["completionItem"] = new JsonObject
                        {
                            ["snippetSupport"] = true,
                            ["insertReplaceSupport"] = true,
                            ["documentationFormat"] = new JsonArray("plaintext", "markdown"),
                            ["resolveSupport"] = new JsonObject
                            {
                                ["properties"] = new JsonArray
                                {
                                    "documentation",
                                    "detail",
                                    "additionalTextEdits"
                                }
                            }
                        }
                    },
                    ["hover"] = new JsonObject(),
                    ["signatureHelp"] = new JsonObject
                    {
                        ["signatureInformation"] = new JsonObject
                        {
                            ["documentationFormat"] = new JsonArray("plaintext", "markdown"),
                            ["parameterInformation"] = new JsonObject
                            {
                                ["labelOffsetSupport"] = true
                            }
                        },
                        ["contextSupport"] = true
                    },
                    ["publishDiagnostics"] = new JsonObject(),
                    ["definition"] = new JsonObject
                    {
                        ["linkSupport"] = true
                    },
                    ["documentSymbol"] = new JsonObject
                    {
                        ["hierarchicalDocumentSymbolSupport"] = true
                    },
                    ["references"] = new JsonObject(),
                    ["rename"] = new JsonObject
                    {
                        ["prepareSupport"] = true
                    },
                    ["codeAction"] = new JsonObject
                    {
                        ["codeActionLiteralSupport"] = new JsonObject
                        {
                            ["codeActionKind"] = new JsonObject
                            {
                                ["valueSet"] = new JsonArray
                                {
                                    "quickfix",
                                    "refactor",
                                    "refactor.extract",
                                    "refactor.inline",
                                    "refactor.rewrite",
                                    "source",
                                    "source.organizeImports"
                                }
                            }
                        },
                        ["resolveSupport"] = new JsonObject
                        {
                            ["properties"] = new JsonArray { "edit" }
                        }
                    },
                    ["formatting"] = new JsonObject(),
                    ["foldingRange"] = new JsonObject
                    {
                        ["lineFoldingOnly"] = false
                    },
                    ["documentHighlight"] = new JsonObject(),
                    ["selectionRange"] = new JsonObject()
                },
                ["workspace"] = new JsonObject
                {
                    ["applyEdit"] = true,
                    ["executeCommand"] = new JsonObject
                    {
                        ["dynamicRegistration"] = false
                    },
                    ["symbol"] = new JsonObject
                    {
                        ["resolveSupport"] = new JsonObject
                        {
                            ["properties"] = new JsonArray { "location" }
                        }
                    }
                }
            },
            ["clientInfo"] = new JsonObject
            {
                ["name"] = "x-pad",
                ["version"] = "0.5.15"
            }
        };

        var result = await RequestAsync("initialize", init);
        _supportsIncrementalSync = LspCapabilities.SupportsIncrementalSync(result);
        _supportsCodeActionResolve = LspCapabilities.SupportsCodeActionResolve(result);
        _supportsRename = LspCapabilities.SupportsRename(result);
        _supportsPrepareRename = LspCapabilities.SupportsPrepareRename(result);
        _supportsWorkspaceSymbol = LspCapabilities.SupportsWorkspaceSymbol(result);
        _supportsWorkspaceSymbolResolve = LspCapabilities.SupportsWorkspaceSymbolResolve(result);
        _supportsDocumentFormatting = LspCapabilities.SupportsDocumentFormatting(result);
        _supportsCompletionResolve = LspCapabilities.SupportsCompletionResolve(result);
        _supportsFoldingRange = LspCapabilities.SupportsFoldingRange(result);
        _supportsDocumentHighlight = LspCapabilities.SupportsDocumentHighlight(result);
        _supportsSelectionRange = LspCapabilities.SupportsSelectionRange(result);
        await NotifyAsync("initialized", new JsonObject());
        _initialized = true;
    }

    public async Task DidOpenAsync(string uri, string languageId, string text, int version = 1)
    {
        if (!_initialized) return;
        await NotifyAsync("textDocument/didOpen", new JsonObject
        {
            ["textDocument"] = new JsonObject
            {
                ["uri"] = uri,
                ["languageId"] = languageId,
                ["version"] = version,
                ["text"] = text
            }
        });
    }

    /// <summary>Full-document sync (always valid).</summary>
    public Task DidChangeAsync(string uri, string text, int version) =>
        DidChangeAsync(uri, version, fullText: text, incremental: null);

    /// <summary>Incremental sync when the server supports it; otherwise falls back to <paramref name="fullTextFallback"/>.</summary>
    public Task DidChangeAsync(
        string uri,
        int version,
        IReadOnlyList<LspContentChange> incremental,
        string fullTextFallback) =>
        DidChangeAsync(
            uri,
            version,
            fullText: _supportsIncrementalSync && incremental.Count > 0 ? null : fullTextFallback,
            incremental: _supportsIncrementalSync && incremental.Count > 0 ? incremental : null);

    private async Task DidChangeAsync(
        string uri,
        int version,
        string? fullText,
        IReadOnlyList<LspContentChange>? incremental)
    {
        if (!_initialized) return;

        JsonArray contentChanges;
        if (incremental is { Count: > 0 })
        {
            contentChanges = new JsonArray();
            foreach (var change in incremental)
            {
                contentChanges.Add(new JsonObject
                {
                    ["range"] = new JsonObject
                    {
                        ["start"] = new JsonObject
                        {
                            ["line"] = change.StartLine,
                            ["character"] = change.StartCharacter
                        },
                        ["end"] = new JsonObject
                        {
                            ["line"] = change.EndLine,
                            ["character"] = change.EndCharacter
                        }
                    },
                    ["text"] = change.Text
                });
            }
        }
        else
        {
            contentChanges = new JsonArray
            {
                new JsonObject { ["text"] = fullText ?? "" }
            };
        }

        await NotifyAsync("textDocument/didChange", new JsonObject
        {
            ["textDocument"] = new JsonObject
            {
                ["uri"] = uri,
                ["version"] = version
            },
            ["contentChanges"] = contentChanges
        });
    }

    public async Task DidCloseAsync(string uri)
    {
        if (!_initialized) return;
        await NotifyAsync("textDocument/didClose", new JsonObject
        {
            ["textDocument"] = new JsonObject { ["uri"] = uri }
        });
    }

    public async Task<IReadOnlyList<LspCompletionItem>> CompletionAsync(
        string uri,
        int line,
        int character,
        string? triggerCharacter = null)
    {
        if (!_initialized)
            return [];

        var parms = new JsonObject
        {
            ["textDocument"] = new JsonObject { ["uri"] = uri },
            ["position"] = new JsonObject { ["line"] = line, ["character"] = character }
        };

        if (!string.IsNullOrEmpty(triggerCharacter))
        {
            parms["context"] = new JsonObject
            {
                ["triggerKind"] = 2,
                ["triggerCharacter"] = triggerCharacter
            };
        }
        else
        {
            parms["context"] = new JsonObject
            {
                ["triggerKind"] = 1
            };
        }

        try
        {
            var result = await RequestAsync("textDocument/completion", parms);
            return LspCompletionParser.ParseCompletion(result);
        }
        catch
        {
            return [];
        }
    }

    /// <summary>
    /// Resolve a completion item that omitted docs or extra edits until follow-up.
    /// Returns null when resolve is unsupported, the item has no raw JSON, or the request fails.
    /// </summary>
    public async Task<LspCompletionItem?> ResolveCompletionAsync(LspCompletionItem item)
    {
        if (!_initialized || !_supportsCompletionResolve || item.Raw is not JsonObject)
            return null;

        try
        {
            if (item.Raw.DeepClone() is not JsonObject raw)
                return null;

            var result = await RequestAsync("completionItem/resolve", raw);
            return LspCompletionParser.ParseItem(result);
        }
        catch
        {
            return null;
        }
    }

    public async Task<string?> HoverAsync(string uri, int line, int character)
    {
        if (!_initialized)
            return null;

        var result = await RequestAsync("textDocument/hover", new JsonObject
        {
            ["textDocument"] = new JsonObject { ["uri"] = uri },
            ["position"] = new JsonObject { ["line"] = line, ["character"] = character }
        });

        return ParseHover(result);
    }

    /// <summary><c>textDocument/foldingRange</c>. Empty when unsupported or the request fails.</summary>
    public async Task<IReadOnlyList<LspFoldingRange>> FoldingRangeAsync(string uri)
    {
        if (!_initialized || !_supportsFoldingRange)
            return [];

        try
        {
            var result = await RequestAsync("textDocument/foldingRange", new JsonObject
            {
                ["textDocument"] = new JsonObject { ["uri"] = uri }
            });
            return LspFoldingRangeParser.Parse(result);
        }
        catch
        {
            return [];
        }
    }

    /// <summary><c>textDocument/documentHighlight</c>. Empty when unsupported or the request fails.</summary>
    public async Task<IReadOnlyList<LspDocumentHighlight>> DocumentHighlightAsync(
        string uri,
        int line,
        int character)
    {
        if (!_initialized || !_supportsDocumentHighlight)
            return [];

        try
        {
            var result = await RequestAsync("textDocument/documentHighlight", new JsonObject
            {
                ["textDocument"] = new JsonObject { ["uri"] = uri },
                ["position"] = new JsonObject { ["line"] = line, ["character"] = character }
            });
            return LspDocumentHighlightParser.Parse(result);
        }
        catch
        {
            return [];
        }
    }

    /// <summary>
    /// <c>textDocument/selectionRange</c> for one caret. Innermost range first.
    /// Empty when unsupported or the request fails.
    /// </summary>
    public async Task<IReadOnlyList<LspTextRange>> SelectionRangeAsync(
        string uri,
        int line,
        int character)
    {
        if (!_initialized || !_supportsSelectionRange)
            return [];

        try
        {
            var result = await RequestAsync("textDocument/selectionRange", new JsonObject
            {
                ["textDocument"] = new JsonObject { ["uri"] = uri },
                ["positions"] = new JsonArray
                {
                    new JsonObject { ["line"] = line, ["character"] = character }
                }
            });
            return LspSelectionRangeParser.Parse(result);
        }
        catch
        {
            return [];
        }
    }

    /// <summary>
    /// <c>textDocument/signatureHelp</c>. Returns null when unsupported or empty.
    /// </summary>
    public async Task<LspSignatureHelp?> SignatureHelpAsync(
        string uri,
        int line,
        int character,
        string? triggerCharacter = null)
    {
        if (!_initialized)
            return null;

        var parms = new JsonObject
        {
            ["textDocument"] = new JsonObject { ["uri"] = uri },
            ["position"] = new JsonObject { ["line"] = line, ["character"] = character }
        };

        if (!string.IsNullOrEmpty(triggerCharacter))
        {
            parms["context"] = new JsonObject
            {
                ["triggerKind"] = 2,
                ["triggerCharacter"] = triggerCharacter,
                ["isRetrigger"] = false
            };
        }
        else
        {
            parms["context"] = new JsonObject
            {
                ["triggerKind"] = 1,
                ["isRetrigger"] = false
            };
        }

        var result = await RequestAsync("textDocument/signatureHelp", parms);
        return LspSignatureHelpParser.Parse(result);
    }

    public async Task<IReadOnlyList<LspLocation>> DefinitionAsync(string uri, int line, int character)
    {
        if (!_initialized)
            return [];

        var result = await RequestAsync("textDocument/definition", new JsonObject
        {
            ["textDocument"] = new JsonObject { ["uri"] = uri },
            ["position"] = new JsonObject { ["line"] = line, ["character"] = character }
        });

        return LspNavigationParser.ParseLocations(result);
    }

    /// <summary>
    /// <c>workspace/symbol</c>. Returns an empty list when unsupported or the request fails.
    /// </summary>
    public async Task<IReadOnlyList<LspWorkspaceSymbol>> WorkspaceSymbolsAsync(
        string query,
        int maxHits = LspNavigationParser.DefaultWorkspaceSymbolMaxHits)
    {
        if (!_initialized || !_supportsWorkspaceSymbol)
            return [];

        try
        {
            var result = await RequestAsync("workspace/symbol", new JsonObject
            {
                ["query"] = query ?? ""
            });
            return LspNavigationParser.ParseWorkspaceSymbols(result, maxHits);
        }
        catch
        {
            return [];
        }
    }

    /// <summary>
    /// Resolve a workspace symbol that omitted <c>location.range</c> until follow-up.
    /// Returns null when resolve is unsupported, the symbol has no raw JSON, or the request fails.
    /// </summary>
    public async Task<LspWorkspaceSymbol?> ResolveWorkspaceSymbolAsync(LspWorkspaceSymbol symbol)
    {
        if (!_initialized || !_supportsWorkspaceSymbolResolve || symbol.Raw is not JsonObject)
            return null;

        try
        {
            if (symbol.Raw.DeepClone() is not JsonObject raw)
                return null;

            var result = await RequestAsync("workspaceSymbol/resolve", raw);
            return LspNavigationParser.ParseWorkspaceSymbol(result);
        }
        catch
        {
            return null;
        }
    }

    public async Task<IReadOnlyList<LspDocumentSymbol>> DocumentSymbolsAsync(string uri)
    {
        if (!_initialized)
            return [];

        var result = await RequestAsync("textDocument/documentSymbol", new JsonObject
        {
            ["textDocument"] = new JsonObject { ["uri"] = uri }
        });

        return LspNavigationParser.ParseDocumentSymbols(result);
    }

    public async Task<IReadOnlyList<LspLocation>> ReferencesAsync(
        string uri,
        int line,
        int character,
        bool includeDeclaration = true)
    {
        if (!_initialized)
            return [];

        var result = await RequestAsync("textDocument/references", new JsonObject
        {
            ["textDocument"] = new JsonObject { ["uri"] = uri },
            ["position"] = new JsonObject { ["line"] = line, ["character"] = character },
            ["context"] = new JsonObject { ["includeDeclaration"] = includeDeclaration }
        });

        return LspNavigationParser.ParseLocations(result);
    }

    public async Task<IReadOnlyList<LspCodeAction>> CodeActionsAsync(
        string uri,
        int startLine,
        int startCharacter,
        int endLine,
        int endCharacter,
        IReadOnlyList<LspDiagnostic>? diagnostics = null)
    {
        if (!_initialized)
            return [];

        var diagArray = new JsonArray();
        if (diagnostics != null)
        {
            foreach (var d in diagnostics)
            {
                diagArray.Add(new JsonObject
                {
                    ["range"] = new JsonObject
                    {
                        ["start"] = new JsonObject
                        {
                            ["line"] = d.Range.Start.Line,
                            ["character"] = d.Range.Start.Character
                        },
                        ["end"] = new JsonObject
                        {
                            ["line"] = d.Range.End.Line,
                            ["character"] = d.Range.End.Character
                        }
                    },
                    ["severity"] = d.Severity,
                    ["message"] = d.Message,
                    ["source"] = d.Source
                });
            }
        }

        var result = await RequestAsync("textDocument/codeAction", new JsonObject
        {
            ["textDocument"] = new JsonObject { ["uri"] = uri },
            ["range"] = new JsonObject
            {
                ["start"] = new JsonObject
                {
                    ["line"] = startLine,
                    ["character"] = startCharacter
                },
                ["end"] = new JsonObject
                {
                    ["line"] = endLine,
                    ["character"] = endCharacter
                }
            },
            ["context"] = new JsonObject
            {
                ["diagnostics"] = diagArray,
                ["only"] = new JsonArray
                {
                    "quickfix",
                    "refactor",
                    "source",
                    "source.organizeImports"
                }
            }
        });

        return LspCodeActionParser.ParseCodeActions(result);
    }

    /// <summary>
    /// Resolve a code action that omitted <c>edit</c> until follow-up.
    /// Returns null when resolve is unsupported, the action has no raw JSON, or the request fails.
    /// </summary>
    public async Task<LspCodeAction?> ResolveCodeActionAsync(LspCodeAction action)
    {
        if (!_initialized || !_supportsCodeActionResolve || action.Raw is not JsonObject)
            return null;

        try
        {
            if (action.Raw.DeepClone() is not JsonObject raw)
                return null;

            var result = await RequestAsync("codeAction/resolve", raw);
            return LspCodeActionParser.ParseCodeAction(result);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// <c>textDocument/prepareRename</c>. When prepare is unsupported, returns default behavior
    /// so the caller can still prompt with the word at the caret.
    /// </summary>
    public async Task<LspPrepareRenameResult> PrepareRenameAsync(string uri, int line, int character)
    {
        if (!_initialized || !_supportsRename)
            return LspPrepareRenameResult.Rejected;

        if (!_supportsPrepareRename)
            return LspPrepareRenameResult.DefaultBehavior;

        try
        {
            var result = await RequestAsync("textDocument/prepareRename", new JsonObject
            {
                ["textDocument"] = new JsonObject { ["uri"] = uri },
                ["position"] = new JsonObject { ["line"] = line, ["character"] = character }
            });
            return LspNavigationParser.ParsePrepareRename(result);
        }
        catch
        {
            return LspPrepareRenameResult.DefaultBehavior;
        }
    }

    /// <summary>
    /// <c>textDocument/rename</c>. Returns null when rename is unsupported or the edit is empty.
    /// </summary>
    public async Task<LspWorkspaceEdit?> RenameAsync(string uri, int line, int character, string newName)
    {
        if (!_initialized || !_supportsRename || string.IsNullOrWhiteSpace(newName))
            return null;

        try
        {
            var result = await RequestAsync("textDocument/rename", new JsonObject
            {
                ["textDocument"] = new JsonObject { ["uri"] = uri },
                ["position"] = new JsonObject { ["line"] = line, ["character"] = character },
                ["newName"] = newName
            });
            return LspCodeActionParser.ParseWorkspaceEdit(result);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// <c>textDocument/formatting</c>. Returns null when formatting is unsupported or the request fails.
    /// An empty list means the server returned no edits (already formatted).
    /// </summary>
    public async Task<IReadOnlyList<LspTextEdit>?> FormatDocumentAsync(
        string uri,
        int tabSize,
        bool insertSpaces)
    {
        if (!_initialized || !_supportsDocumentFormatting)
            return null;

        try
        {
            var result = await RequestAsync("textDocument/formatting", new JsonObject
            {
                ["textDocument"] = new JsonObject { ["uri"] = uri },
                ["options"] = new JsonObject
                {
                    ["tabSize"] = Math.Max(1, tabSize),
                    ["insertSpaces"] = insertSpaces
                }
            });
            return LspCodeActionParser.ParseTextEdits(result);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// <c>workspace/executeCommand</c> against the already-running language server (not a shell).
    /// Returns a <see cref="LspWorkspaceEdit"/> when the result itself is an edit; otherwise null.
    /// Servers may also push edits via <c>workspace/applyEdit</c> during this call.
    /// </summary>
    public async Task<LspWorkspaceEdit?> ExecuteCommandAsync(LspCommand command)
    {
        if (!_initialized || string.IsNullOrWhiteSpace(command.Command))
            return null;

        try
        {
            var parameters = new JsonObject
            {
                ["command"] = command.Command
            };
            if (command.Arguments != null)
                parameters["arguments"] = command.Arguments.DeepClone();

            var result = await RequestAsync("workspace/executeCommand", parameters);
            return LspCodeActionParser.ParseWorkspaceEdit(result);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Wait until in-flight <c>workspace/applyEdit</c> handlers finish, or <paramref name="timeout"/> elapses.
    /// </summary>
    public async Task WaitForPendingApplyEditsAsync(TimeSpan timeout)
    {
        var idle = _applyEditsIdle.Task;
        if (idle.IsCompleted)
            return;

        await Task.WhenAny(idle, Task.Delay(timeout));
    }

    private static string? ParseHover(JsonNode? node)
    {
        if (node == null)
            return null;

        var contents = node["contents"];
        if (contents == null)
            return null;

        if (contents is JsonValue value)
            return value.ToString();

        if (contents["value"] != null)
            return contents["value"]!.GetValue<string>();

        if (contents is JsonArray array)
        {
            var parts = new List<string>();
            foreach (var part in array)
            {
                if (part is JsonValue v)
                    parts.Add(v.ToString());
                else if (part?["value"] != null)
                    parts.Add(part["value"]!.GetValue<string>());
            }
            return string.Join("\n", parts);
        }

        return contents.ToJsonString();
    }

    private async Task<JsonNode?> RequestAsync(string method, JsonObject parameters)
    {
        var id = Interlocked.Increment(ref _nextId);
        var tcs = new TaskCompletionSource<JsonNode?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = tcs;

        var message = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id,
            ["method"] = method,
            ["params"] = parameters
        };
        await WriteAsync(message);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await using var reg = timeout.Token.Register(() => tcs.TrySetResult(null));
        return await tcs.Task;
    }

    private Task NotifyAsync(string method, JsonObject parameters)
    {
        var message = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["method"] = method,
            ["params"] = parameters
        };
        return WriteAsync(message);
    }

    private async Task WriteAsync(JsonObject message)
    {
        var json = message.ToJsonString(JsonOptions);
        var body = Encoding.UTF8.GetBytes(json);
        var header = Encoding.ASCII.GetBytes($"Content-Length: {body.Length}\r\n\r\n");
        await _stdin.WriteAsync(header);
        await _stdin.WriteAsync(body);
        await _stdin.FlushAsync();
    }

    private async Task ReadLoopAsync(CancellationToken ct)
    {
        var buffer = new MemoryStream();
        var readBuffer = new byte[4096];

        try
        {
            while (!ct.IsCancellationRequested)
            {
                var read = await _stdout.ReadAsync(readBuffer.AsMemory(0, readBuffer.Length), ct);
                if (read == 0)
                    break;

                buffer.Write(readBuffer, 0, read);
                while (TryConsumeMessage(buffer, out var message))
                    await HandleMessageAsync(message);
            }
        }
        catch
        {
            // Server exited
        }
    }

    private static bool TryConsumeMessage(MemoryStream buffer, out JsonNode? message)
    {
        message = null;
        var data = buffer.ToArray();
        var text = Encoding.UTF8.GetString(data);
        var headerEnd = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
        if (headerEnd < 0)
            return false;

        var headers = text[..headerEnd];
        var length = 0;
        foreach (var line in headers.Split("\r\n"))
        {
            if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                length = int.Parse(line["Content-Length:".Length..].Trim());
        }

        var bodyStart = headerEnd + 4;
        var bodyBytes = Encoding.UTF8.GetBytes(text[bodyStart..]);
        // Use original byte offsets more carefully
        var headerByteCount = Encoding.UTF8.GetByteCount(text[..bodyStart]);
        if (data.Length < headerByteCount + length)
            return false;

        var jsonBytes = data.AsSpan(headerByteCount, length);
        message = JsonNode.Parse(Encoding.UTF8.GetString(jsonBytes));

        var remaining = data.AsSpan(headerByteCount + length).ToArray();
        buffer.SetLength(0);
        buffer.Write(remaining);
        return true;
    }

    private async Task HandleMessageAsync(JsonNode? message)
    {
        if (message == null)
            return;

        var method = message["method"]?.GetValue<string>();
        var idNode = message["id"];

        // Client ← server response (our request)
        if (idNode != null && method == null)
        {
            if (TryGetPendingId(idNode, out var id) && _pending.TryRemove(id, out var tcs))
                tcs.TrySetResult(message["result"]);
            return;
        }

        // Server → client request
        if (idNode != null && method == "workspace/applyEdit")
        {
            await HandleApplyEditRequestAsync(idNode, message["params"]);
            return;
        }

        if (method == "textDocument/publishDiagnostics")
        {
            var parms = message["params"];
            if (parms == null) return;
            var uri = parms["uri"]?.GetValue<string>() ?? "";
            var diagnostics = new List<LspDiagnostic>();
            if (parms["diagnostics"] is JsonArray arr)
            {
                foreach (var d in arr)
                {
                    if (d == null) continue;
                    diagnostics.Add(new LspDiagnostic
                    {
                        Message = d["message"]?.GetValue<string>() ?? "",
                        Severity = d["severity"]?.GetValue<int>() ?? 1,
                        Source = d["source"]?.GetValue<string>(),
                        Range = new LspRange
                        {
                            Start = new LspPosition
                            {
                                Line = d["range"]?["start"]?["line"]?.GetValue<int>() ?? 0,
                                Character = d["range"]?["start"]?["character"]?.GetValue<int>() ?? 0
                            },
                            End = new LspPosition
                            {
                                Line = d["range"]?["end"]?["line"]?.GetValue<int>() ?? 0,
                                Character = d["range"]?["end"]?["character"]?.GetValue<int>() ?? 0
                            }
                        }
                    });
                }
            }
            DiagnosticsReceived?.Invoke(uri, diagnostics);
        }
    }

    private async Task HandleApplyEditRequestAsync(JsonNode idNode, JsonNode? parms)
    {
        BeginApplyEdit();
        var applied = false;
        try
        {
            var edit = LspCodeActionParser.ParseWorkspaceEdit(parms?["edit"]);
            if (edit != null && ApplyEditRequested != null)
            {
                try
                {
                    applied = await ApplyEditRequested(edit);
                }
                catch
                {
                    applied = false;
                }
            }

            await ReplyAsync(idNode, new JsonObject { ["applied"] = applied });
        }
        finally
        {
            EndApplyEdit();
        }
    }

    private void BeginApplyEdit()
    {
        if (Interlocked.Increment(ref _applyEditInFlight) == 1)
            _applyEditsIdle = NewIdleTcs();
    }

    private void EndApplyEdit()
    {
        if (Interlocked.Decrement(ref _applyEditInFlight) == 0)
            _applyEditsIdle.TrySetResult();
    }

    private async Task ReplyAsync(JsonNode id, JsonNode result)
    {
        var message = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id.DeepClone(),
            ["result"] = result
        };
        await WriteAsync(message);
    }

    private static bool TryGetPendingId(JsonNode idNode, out int id)
    {
        id = 0;
        try
        {
            id = idNode.GetValue<int>();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static List<string> SplitCommand(string commandLine)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;
        foreach (var ch in commandLine)
        {
            if (ch == '"')
            {
                inQuotes = !inQuotes;
                continue;
            }
            if (char.IsWhiteSpace(ch) && !inQuotes)
            {
                if (current.Length > 0)
                {
                    result.Add(current.ToString());
                    current.Clear();
                }
                continue;
            }
            current.Append(ch);
        }
        if (current.Length > 0)
            result.Add(current.ToString());
        return result;
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        try
        {
            if (_initialized)
                await NotifyAsync("shutdown", new JsonObject());
        }
        catch { /* ignore */ }

        try
        {
            if (!_process.HasExited)
                _process.Kill(entireProcessTree: true);
        }
        catch { /* ignore */ }

        _process.Dispose();
        _cts.Dispose();
    }
}
