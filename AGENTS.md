# AGENTS.md - x-pad

## Project Overview

x-pad is a modern cross-platform notepad built with Avalonia UI and AvaloniaEdit.
It targets a lightweight Notepad/Notepad++/Notepad4 replacement with tabs, syntax
highlighting (TextMate), completions, session restore, and optional LSP. See
[README.md](README.md) for the user-facing overview and feature highlights.

## Useful Commands

```bash
# Restore, build, run, test
dotnet restore
dotnet build
dotnet run
dotnet test
dotnet run -c Release

# Open an existing file or create an empty buffer (Save creates the file)
dotnet run -- path\to\file.txt
dotnet run -- missing-new.txt
xpad --help

# Global xpad via Bun link → bin/Release/net10.0/xpad.exe
dotnet build -c Release
bun link
xpad path\to\file.txt

# Publish (Windows x64) — framework-dependent to publish/win-x64
pwsh scripts/publish-win-x64.ps1
# Self-contained single-file to publish/win-x64-sc
pwsh scripts/publish-win-x64.ps1 -Mode selfcontained

# Optional Open-with / SendTo helper
pwsh scripts/install-open-with.ps1 -ExePath .\publish\win-x64\xpad.exe

# Microsoft Store MSIX (self-contained win-x64 folder layout → .msix)
# Needs Windows SDK (makeappx). Defaults to XPad.Dev for local -Install sideload.
pwsh scripts/publish-msix.ps1 -Install
pwsh scripts/publish-msix.ps1 `
  -PackageName "<Partner Center identity name>" `
  -Publisher "<CN=...>" `
  -PublisherDisplayName "<publisher display name>"

# Cut a release (patch bump default): bump csproj/package.json, CHANGELOG, tag, push
# Tag push triggers .github/workflows/release.yml (artifacts + GitHub Release).
# When PARTNER_CENTER_TENANT_ID / SELLER_ID / CLIENT_ID / CLIENT_SECRET are set,
# the same workflow also packs an unsigned Store MSIX and submits product 9P88NMM8F1WL
# (https://apps.microsoft.com/detail/9p88nmm8f1wl?cid=DevShareMCLPCS&hl=de-DE&gl=US).
# Missing any of those secrets skips the Store submit steps.
# Portal-created in-progress submissions block msstore publish until deleted in Partner Center.
pwsh scripts/release.ps1
pwsh scripts/release.ps1 -Bump minor
pwsh scripts/release.ps1 -Version 1.0.0
pwsh scripts/release.ps1 -DryRun
```

PowerShell scripts live in `scripts/`: `publish-win-x64.ps1`,
`publish-msix.ps1`, `install-open-with.ps1`, `smoke-cli.ps1`,
`smoke-single-instance.ps1`, `smoke-workspace.ps1`, `release.ps1`,
`xpad.js` (Bun/npm bin launcher). MSIX manifest template:
`packaging/windows/AppxManifest.xml`.

## Technologies

- **.NET 10.0** (`net10.0`), C# with nullable reference types enabled
- **Avalonia UI 12.1.4** — Desktop, Fluent theme, Inter fonts
- **AvaloniaEdit 12** (`Avalonia.AvaloniaEdit` 12.0.0) + `AvaloniaEdit.TextMate` 12.0.0
- **TextMateSharp.Grammars 2.0.3** — bundled syntax grammars
- **CommunityToolkit.Mvvm 8.4.2** — MVVM helpers
- **Iciclecreek.Avalonia.Terminal 4.1.4** — embedded ConPTY terminal
- **QuestPDF 2026.9.2** — PDF export
- **System.Drawing.Common 9.0.4** — printing (Windows)
- **AvaloniaUI.DiagnosticsSupport 2.2.3** — Debug builds only
- **Tests:** xUnit 2.9.3, Microsoft.NET.Test.Sdk 17.14.1, coverlet.collector 6.0.4 (in `x-pad.Tests/`)

## Architecture

- **Views/** — MainWindow, DocumentEditor (AvaloniaEdit host), FileTreePanel, Preferences
  (sidebar pages), Find in Open Tabs / Find in Folder dialogs
- **ViewModels/** — MainWindowViewModel, DocumentViewModel (`TextDocument` owned per tab),
  PreferencesViewModel, FileTreeViewModel
- **Services/** — FileService (encoding/BOM/line endings + re-decode), SessionService,
  SettingsService, RecoveryService, OpenFileWatcher, TabSearch, DiskSearch / DiskReplace,
  WorkspaceService, LargeFilePolicy, FormatService / FormatCommandHelper,
  EditorThemeService, SingleInstanceService, UpdateService (GitHub Releases),
  LanguageHelper, DiffService, Ai/* (OpenAI-compatible inline completion), Lsp/*
- **Editor/** — completion helpers (word + LSP insert/snippets), IndentStyle detection, InlineGhostText (AI preview), OccurrenceSelectionController, MultiCaretController
- **Models/** — AppSettings, FileSnapshot, LineEndingKind

## Features

- Tabbed editing with dirty close prompts, tab × / middle-click / Ctrl+Tab / move tab / reopen closed (`Ctrl+Shift+T`); File → New Window (`Ctrl+Shift+N`) for a second window with its own tabs
- AvaloniaEdit: line numbers, TextMate highlighting, SearchPanel, folding (fold/unfold all; LSP `foldingRange` when advertised, else brace folds), zoom, indent guides, font family prefs
- Status-bar language override (TextMate) + encoding / EOL / Tabs↔Spaces cycle; external-change handling on focus, tab switch, and file watcher (Preferences → Saving: auto-reload clean tabs; dirty tabs still prompt)
- Per-buffer indent: detect tabs vs spaces from leading whitespace; Tab + auto-indent follow the buffer (prefs default for new/empty)
- Per-tab word wrap (`Alt+Z`); Preferences Word Wrap is the default for new tabs only
- Bracket match/jump, word highlight (LSP `documentHighlight` when advertised), multi-occurrence edit, select line (`Ctrl+L`), expand/shrink selection (`Shift+Alt+Right` / `Shift+Alt+Left`; LSP `selectionRange` with local word/line/document fallback), auto-indent, line/block comments (follow language override; HTML/XML `<!-- -->`)
- True multi-cursor (`MultiCursorEnabled`, default on): independent carets, add above/below (`Ctrl+Alt+Up` / `Ctrl+Alt+Down`), Alt+click, column insert (`Shift+Alt+Insert`); Preferences can disable it so occurrence `Ctrl+D` is the path; large files skip multi-cursor
- Bookmarks (`Ctrl+F2` / `F2` / `Shift+F2`), find next/previous of selection (`Ctrl+F3` / `Ctrl+Shift+F3`), find/replace in selection (`Alt+L`), rectangular selection (Alt+drag)
- Command palette (`Ctrl+Shift+P`) for actions + recent files
- Quick Open (`Ctrl+P`) for open tabs + recent files; Preferences Shortcuts include a VS Code preset
- Session restore with selected tab + caret; dirty/untitled buffers round-trip via `session.json` on clean exit; named snapshots in `sessions/` (File → Session) capture tabs, split state, and the current single workspace root
- Crash recovery for dirty/untitled buffers (`recovery/` under the data directory); clean exit clears crash snapshots after session save
- Portable mode: create `XPad-data` beside the executable (unpackaged only); otherwise `%APPDATA%/XPad/` — MSIX always uses AppData; no auto-migrate
- Case/sort/join/trim + remove empty/duplicate lines; insert spaces vs tabs pref; trim + final newline on save; optional `.bak` backup on save
- Format Document (`Shift+Alt+F`) / format on save: external `FormatCommand` with `$FILE` when set, else LSP document formatting; optional extension filter
- Find / replace in open tabs (`Ctrl+Shift+F`): match case, whole word, regex, replace / replace all (500-hit cap)
- Compare with Saved (`Ctrl+Alt+D`) and Compare Files (`Ctrl+Alt+C`): line-level side-by-side / unified diff; files over 8 MB are skipped
- Open Folder (`Ctrl+Shift+O`) + explorer sidebar (context menu: new file/folder, rename, delete to recycle bin, copy/cut/paste, refresh); View → Explorer opens last workspace or home when none is open; find/replace in folder (`Ctrl+Shift+H`); excludes `.git` / `node_modules` / `bin` / `obj` / `.vs`; LSP `rootUri` follows the workspace folder
- Optional autosave (prefs: interval seconds; 0 = off)
- Word completion (`Ctrl+Space`) + optional stdio LSP (completion with docs, `completionItem/resolve`, `textEdit` / snippets / `additionalTextEdits`; hover; signature help on `(`/`,` or `Ctrl+Shift+Space`; diagnostics + squiggles + Problems dock `Ctrl+Shift+M`; F12 definition; Shift+F12 references; Ctrl+T workspace symbols with `workspaceSymbol/resolve` for URI-only hits; Ctrl+Shift+. outline; Ctrl+. code actions with WorkspaceEdit text edits + create/rename/delete files + `workspace/executeCommand`; Ctrl+Shift+R rename symbol; `textDocument/formatting` when `FormatCommand` is blank; `foldingRange` / `documentHighlight` / `selectionRange` when advertised)
- Optional AI ghost-text completions (default `Ctrl+Alt+Space`, Preferences → AI trigger key / Shortcuts; Tab accept) via OpenAI-compatible providers (Kilo Free = `kilo-auto/free` + Gateway API key; Ollama / custom); AI Debug dock (`Ctrl+Shift+D` / Preferences → AI debug mode); off by default
- Encoding + BOM + CRLF/LF/CR preserved on save; re-decode from kept source bytes (UTF-8 / BOM / UTF-16 LE+BE / Latin-1)
- Read-only mode (from file attributes + File menu toggle); status-bar `RO` indicator
- Large-file guard (above 8 MB): plain open, skip folding / word completion / full-text LSP
- Duplicate/move line, show whitespace, print (Windows), always on top
- Session restore (`session.json` via `AppPaths`); named snapshots (`sessions/` via `SessionService`); dock chrome layout (`layout.json` via `DockLayoutService`, documents from `Tabs` ItemsSource only)
- Dock.Avalonia shell: `DockControl` in `MainWindow`, explorer/terminal/Problems/AI-debug tools under `ViewModels/Dock/`, `DockLayoutSanitizer` strips saved documents on load
- Settings / Preferences sidebar (`settings.json` via `AppPaths`) — Editor / Saving / Appearance / Formatter / LSP / AI / Shortcuts / Updates (`KeyBindings` overrides)
- View menu: checkable toggles, grouped Split / Zoom / Tabs / Folding / Bookmarks / Theme; Encoding under File; Edit → Transform submenu
- Split editor (`FEAT-010`): `SplitDocumentViewModel` per tab (`Tab.Split`), both panes share the tab's `TextDocument`; vertical/horizontal (`Ctrl+Alt+V/H`), close pane `Ctrl+Alt+W` keeps buffer + undo, optional sync scroll/cursor (`Ctrl+Alt+,/./`), focus panes `Ctrl+Alt+Left/Right`; split + sync state round-trips in session and closed-tab snapshots; legacy `DocumentViewModel.IsSplit/SplitVertical` forward to `Split`
- GitHub Releases updater (`Help → Check for Updates`, optional startup check); publish writes `xpad.install.json` for asset matching; MSIX/Store installs skip GitHub updates (`PackageIdentity`)
- Windows single-instance + named-pipe file handoff; CLI open-or-create paths (`xpad --help`)
- `package.json` + `scripts/xpad.js` for `bun link` → Release `xpad.exe`
- Copy full path / Reveal in Explorer; status bar shows file path
- Tools: SendTo shortcut + per-user Open With (common text/code types)
- Reload from disk (prompts when dirty)
- Themes: Dark / Light / System / Monokai / Hacker / AMOLED / GitHub (TextMate + editor surface); import XML/binary `.tmTheme` or VS Code JSON via View → Theme or Preferences → Appearance (copied to `themes/` under `AppPaths`; binary plists stored as JSON; JSON `include` files flattened on import; `semanticTokenColors` mapped onto TextMate scopes; `themes/` is watched so dropped files refresh View → Theme)
- Minimize to tray (pref) with Recent submenu; editor context menu (invert select, Search Web)
- Tab Open With (VS Code / Cursor / Windows Terminal); Favorites (File → Add/Open + tab context); double-click empty tab strip for a new blank tab; Export as PDF; embedded ConPTY terminal (Ctrl+`)

## Daily-driver smoke checklist

```bash
pwsh scripts/smoke-cli.ps1
pwsh scripts/smoke-single-instance.ps1   # skips if xpad already running
pwsh scripts/smoke-workspace.ps1         # Open Folder / disk search unit smoke
dotnet run -- path\to\file.txt
dotnet run -- missing-new.txt            # empty buffer, Save creates file
dotnet run -- path\to\folder             # open workspace folder
pwsh scripts/install-open-with.ps1 -ExePath .\publish\win-x64\xpad.exe
```

Manual: tabs + dirty close, dark theme, syntax highlight, Find/Replace, find in open tabs
(replace), Open Folder + Find in Folder, encoding re-decode, read-only, completions, bookmarks,
`Ctrl+/` comment, Save trim, crash recovery after kill, Open with → X-Pad.

## Best Practices

- Keep `TextDocument` as the source of truth — do not two-way bind large strings.
- Track dirty state via `UndoStack.IsOriginalFile` / `MarkAsOriginalFile()`.
- Route all file I/O through `FileService` so encoding round-trips stay correct.
- Treat LSP servers as optional and configured in settings; missing servers are ignored.
- Keep `x-pad.Tests/**` excluded from the WinExe project globs (`DefaultItemExcludes`).
- Log UI exceptions to `crash.log` under the data directory (`AppPaths`) and handle them so the process stays up.
- Keep unit tests in `x-pad.Tests/` (xUnit) and run `dotnet test` before considering a change complete.

## Guidelines

- Use PowerShell-compatible commands on Windows (`Get-ChildItem`, `Remove-Item`, `Copy-Item`,
  `Move-Item`); write files with tools rather than shell redirection when content has special characters.
- Preserve the MVVM split: views in `Views/`, state and commands in `ViewModels/`, reusable
  logic in `Services/`, small helpers in `Editor/`, and data types in `Models/`.
- Keep user data under `AppPaths.DataDirectory` (`%APPDATA%/XPad/` or portable `XPad-data/`); do not
  hardcode per-user paths.
- Route window shortcuts through `KeyBindingCatalog` / `KeyBindingApplier` (not hard-coded `Window.KeyBindings`).
- Keep errors non-fatal for the user: degrade gracefully (e.g., missing LSP servers) and log
  unexpected UI failures instead of terminating the process.
- Preserve the existing Dark / Light / System / Monokai / Hacker / AMOLED / GitHub theme support
  when changing the UI, and prefer a dark appearance as the default.
- Verify changes with `dotnet test` and the daily-driver smoke checklist above before calling
  work complete.
- Keep this file and `README.md` in sync when scripts, dependencies, or workflows change.

## Learned User Preferences

- Prefer draft PRs from new `cursor/` feature branches; do not commit or push directly to `main`.
- Usual ship path after merge: cut the release with `pwsh scripts/release.ps1` when that next step is suggested.
- Prefer `/release-batch` cadence: one shippable batch, implement the attached plan, then open a draft PR.
- Prefer Notepad++ / VS Code–style editing habits (e.g. find-next-of-selection, VS Code keybinding preset, VS Code–like AI ghost-text UX).
- Keep dark UI as the default product look; Cursor rules for this repo were generated with the Hybrid approach.

## Learned Workspace Facts

- Public GitHub repo is `involvex/x-pad`; docs site is `site/` on GitHub Pages (`https://involvex.github.io/x-pad/`), including Store privacy at `site/privacy.html`.
- Microsoft Store product id is `9P88NMM8F1WL`; Partner Center package identity has used `Einzelunternehmen.X-Pad` — same-version MSIX uploads with different contents fail validation, so bump the package version after content or publisher changes.
- Portal-created in-progress Partner Center submissions block automated `msstore` publish until deleted in Partner Center.
- Kilo AI completions use Gateway `https://api.kilo.ai/api/gateway` with model `kilo-auto/free`; auth needs the Gateway API key from app.kilo.ai Profile (not an extension session token).
- Embedded ConPTY (`Iciclecreek.Avalonia.Terminal`) has repeatedly thrown unobserved `NullReferenceException` in `TerminalView.MaxScrollback` during process launch — keep terminal lifecycle defensive and watch for regressions.
- TextMateSharp `ThemeReader` parses JSON themes only; XML `.tmTheme` files are converted to JSON in `TextMateThemeLoader` before load.
