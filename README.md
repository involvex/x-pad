# X-Pad

A lightweight Notepad / Notepad++ / Atom-style editor for daily text editing —
tabs, TextMate syntax highlighting, session restore, and optional LSP/AI,
without IDE weight. Built with **.NET 10**, **Avalonia UI**, and
**AvaloniaEdit**.

[![Get it from Microsoft Store](https://get.microsoft.com/images/en-us%20dark.svg)](https://get.microsoft.com/installer/download/9P88NMM8F1WL?referrer=appbadge)

## Get X-Pad

- **Microsoft Store** (Windows, auto-updates):
  [apps.microsoft.com/detail/9p88nmm8f1wl](https://apps.microsoft.com/detail/9p88nmm8f1wl?cid=DevShareMCLPCS&hl=de-DE&gl=US)
  — product `9P88NMM8F1WL`
- **Release ZIP** (no install, portable): `xpad-win-x64.zip` or
  `xpad-win-x64-selfcontained.zip` from
  [GitHub Releases](https://github.com/involvex/x-pad/releases). Create an
  `XPad-data` folder beside `xpad.exe` for fully portable settings/data.
- **From source / dev machine:** `dotnet run` (see [Quick start](#quick-start))

Full install/uninstall guidance: [docs/getting-started.md](docs/getting-started.md).
Documentation site: <https://involvex.github.io/x-pad/>.

## Screenshots

![X-Pad editing a C# file](docs/assets/screenshot-editor.png)

![X-Pad diff view (Compare with Saved)](docs/assets/screenshot-diff.png)

![X-Pad Preferences, Appearance page](docs/assets/screenshot-preferences.png)

## Features

- **Tabs & session** — dirty close prompts, pinned tabs, reopen closed tabs
  (`Ctrl+Shift+T`), new window (`Ctrl+Shift+N`); session restore of files,
  caret positions, and unsaved buffers; named session snapshots
  (File → Session) with tabs, split state, and the current folder; crash
  recovery snapshots.
- **Split editor** — vertical (`Ctrl+Alt+V`) or horizontal (`Ctrl+Alt+H`) split
  of the active tab; both panes share one buffer (edits, dirty state, and undo
  are shared, closing a pane keeps everything); optional sync scroll
  (`Ctrl+Alt+,`) and sync cursor (`Ctrl+Alt+.`); close split `Ctrl+Alt+W`.
- **Syntax & themes** — TextMate highlighting; Dark / Light / System /
  Monokai / Hacker / AMOLED / GitHub themes; import XML or binary `.tmTheme`
  or VS Code JSON themes (`include` files and `semanticTokenColors` resolved
  on load). Files dropped into the `themes/` library appear in View → Theme
  without restarting.
- **Finding** — find/replace in buffer, in selection (`Alt+L`), in open tabs
  (`Ctrl+Shift+F`), and in folders (`Ctrl+Shift+H`); find next/previous of
  selection (`Ctrl+F3`); case / whole-word / regex throughout.
- **Compare** — Compare with Saved (`Ctrl+Alt+D`) and Compare Files
  (`Ctrl+Alt+C`): side-by-side or unified line diff (files over 8 MB skipped).
- **Multi-cursor** — true multi-cursor on by default: `Ctrl+D` next
  occurrence, `Ctrl+Shift+L` all occurrences, `Ctrl+Alt+Up/Down` carets,
  Alt+click, column insert (`Shift+Alt+Insert`), rectangular selection.
- **Editing** — bookmarks (`Ctrl+F2`/`F2`), bracket match/jump, expand/shrink
  selection, select line (`Ctrl+L`), duplicate/move line, case transforms,
  join lines, line/block comments (`Ctrl+/`), auto-indent, per-tab word wrap
  (`Alt+Z`), per-buffer tabs-vs-spaces detection.
- **File fidelity** — encoding, BOM, and CRLF/LF/CR preserved on save;
  re-decode from disk bytes (incl. UTF-16 BE); read-only buffers; optional
  `.bak` backup, autosave, trim + final newline, format on save.
- **Workspace** — Open Folder (`Ctrl+Shift+O`) with file-tree explorer
  (new/rename/delete/copy/paste), favorites, embedded terminal (`Ctrl+\``),
command palette (`Ctrl+Shift+P`), Quick Open (`Ctrl+P`).
- **Language tools** — word completion plus optional stdio LSP (hover,
  completions with resolve/snippets, signature help, Problems dock,
  go-to-definition `F12`, references, workspace symbols `Ctrl+T`, outline,
  code actions `Ctrl+.`, rename `Ctrl+Shift+R`, formatting, folding ranges,
  document highlight, selection ranges) and optional AI ghost text
  (`Ctrl+Alt+Space`, Tab to accept) via OpenAI-compatible providers
  (Kilo Free, Ollama, custom). See [docs/lsp-and-ai.md](docs/lsp-and-ai.md).
- **Platform** — CLI open-or-create (`xpad file`, `xpad folder`, `xpad
--help`), Windows single-instance file handoff, Send to / Open with
  helpers, large-file guard (8 MB+ opens plain), GitHub Releases updater
  (Store installs use the Store instead), minimize-to-tray, PDF export,
  printing.

Settings and recovery live under `%APPDATA%\XPad\` by default
(`settings.json`, `session.json`, `sessions\`, `layout.json`, `recovery/`,
`themes/`, `crash.log`) — or in a portable `XPad-data\` folder beside the exe.
Store/MSIX installs always use AppData. Details:
[docs/getting-started.md](docs/getting-started.md) ·
[docs/troubleshooting.md](docs/troubleshooting.md).

## Documentation

| Guide                                                          | Contents                                                        |
| -------------------------------------------------------------- | --------------------------------------------------------------- |
| [docs/README.md](docs/README.md)                               | Documentation index + screenshots                               |
| [docs/getting-started.md](docs/getting-started.md)             | Store/ZIP install, portable mode, shell integration, uninstall  |
| [docs/shortcuts.md](docs/shortcuts.md)                         | All default shortcuts (verified against the keybinding catalog) |
| [docs/lsp-and-ai.md](docs/lsp-and-ai.md)                       | Language servers and AI ghost-text setup                        |
| [docs/troubleshooting.md](docs/troubleshooting.md)             | Recovery, `crash.log`, data folders, common Windows problems    |
| [docs/maintainers/releasing.md](docs/maintainers/releasing.md) | Publishing, MSIX/Store packaging, release process (maintainers) |

## Quick start

```bash
dotnet restore
dotnet build
dotnet run
dotnet test
```

```bash
dotnet run -- path\to\file.txt
dotnet run -- new-notes.txt    # empty buffer; Save creates the file
dotnet run -- path\to\folder   # open as workspace
xpad --help
```

Global `xpad` command via Bun link (points at the Release build):

```bash
dotnet build -c Release
bun link
xpad path\to\file.txt
```

## Development

```bash
bun run format          # dotnet format x-pad.slnx
dotnet test             # xUnit suite in x-pad.Tests/
pwsh scripts/smoke-cli.ps1
```

Architecture (Views / ViewModels / Services / Editor / Models), commands, and
contributor notes: [AGENTS.md](AGENTS.md). Maintainer publishing/MSIX/release
runbook: [docs/maintainers/releasing.md](docs/maintainers/releasing.md).

## Updates

**Help → Check for Updates** queries
[GitHub Releases](https://github.com/involvex/x-pad/releases/latest);
published installs update in place after confirmation (startup checks at
most every 12 hours, never auto-download). Microsoft Store / MSIX installs
skip this path — the Store handles updates.

## Support

X-Pad is free and open source. If it is useful to you, you can support its
development via [GitHub Sponsors](https://github.com/sponsors/involvex),
[Buy Me a Coffee](https://buymeacoffee.com/involvex), or
[PayPal](https://paypal.me/involvex) — thank you!

## License

Project code is released under the
[MIT License](https://github.com/involvex/x-pad/blob/main/LICENSE); check
third-party package licenses (Avalonia, TextMateSharp, etc.) for
redistribution.
