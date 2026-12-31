# X-Pad documentation

User guides for X-Pad (this index describes **release v0.5.21**). The
[project README](../README.md) is the short overview; everything deeper lives
here. The rendered site at <https://involvex.github.io/x-pad/> mirrors the
highlights.

## Guides

| Guide                                                           | What's in it                                                                                                  |
| --------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------- |
| [Getting started](getting-started.md)                           | Install via the Microsoft Store or release ZIP, portable `XPad-data` mode, "Send to" / "Open with", uninstall |
| [Keyboard shortcuts](shortcuts.md)                              | Every default shortcut, verified against `Services/KeyBindingCatalog.cs`                                      |
| [LSP and AI](lsp-and-ai.md)                                     | Optional language servers (hover, completion, go-to-definition, …) and AI ghost-text completions              |
| [Troubleshooting](troubleshooting.md)                           | Crash recovery, `crash.log`, data folders, and typical Windows problems                                       |
| [Maintainers: releasing](maintainers/releasing.md)              | Publishing, MSIX/Store packaging, and the release process (maintainers only)                                  |
| [Privacy policy](https://involvex.github.io/x-pad/privacy.html) | What data X-Pad does and does not send anywhere                                                               |

## Screenshots

![X-Pad editing a C# file](assets/screenshot-editor.png)

![X-Pad diff view (Compare with Saved)](assets/screenshot-diff.png)

![X-Pad Preferences, Appearance page](assets/screenshot-preferences.png)

## Historical design notes

The `0.x-*.md` files in this folder are **historical design notes** from the
0.4–0.12 development phase. They record why features were built the way they
were and carry a banner saying so; shipped behaviour may since have moved on.
For current behaviour, trust the guides above and the code — not these notes.

| Note                                                                                                | Topic                                                 |
| --------------------------------------------------------------------------------------------------- | ----------------------------------------------------- |
| [0.4 workspace + disk search](0.4-workspace-disk-search.md)                                         | Open Folder, file tree, find/replace on disk          |
| [0.5 LSP navigation](0.5-lsp-navigation.md)                                                         | Go-to-definition, references, outline                 |
| [0.6 code actions](0.6-code-actions.md)                                                             | `Ctrl+.` quick fixes with text edits                  |
| [0.7 LSP rename](0.7-lsp-rename.md)                                                                 | Rename symbol                                         |
| [0.8 workspace symbols](0.8-workspace-symbols.md)                                                   | `Ctrl+T` go to symbol in workspace                    |
| [0.9 WorkspaceEdit file operations](0.9-workspace-edit-files.md)                                    | Create/rename/delete files from code actions          |
| [0.10 `workspace/executeCommand`](0.10-execute-command.md)                                          | Command-only code actions                             |
| [0.11 LSP formatting](0.11-lsp-formatting.md)                                                       | `textDocument/formatting` as `Shift+Alt+F` fallback   |
| [0.12 folding / highlight / selection](0.12-lsp-folding-highlight-selection.md)                     | `foldingRange`, `documentHighlight`, `selectionRange` |
| [Implementation plan: workspace disk search](superpowers/plans/2026-11-22-workspace-disk-search.md) | Superpowers plan behind the 0.4 work                  |

## Repository docs

- [README](../README.md) — feature overview, Store/ZIP install links, quick start
- [AGENTS.md](../AGENTS.md) — architecture, commands, and contributor handoff notes
- [CHANGELOG](../CHANGELOG.md) — release-by-release changes
