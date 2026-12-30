# X-Pad

Lightweight Notepad / Notepad++ / Atom-style editor for daily text editing.

Built with **.NET 10**, **Avalonia UI**, and **AvaloniaEdit** (TextMate highlighting).

**Documentation:** [involvex.github.io/x-pad](https://involvex.github.io/x-pad/) — preview locally by opening [`site/index.html`](site/index.html).

## Highlights

- Tabs, dirty close prompts, session restore (files + caret, including unsaved buffers); File → New Window (`Ctrl+Shift+N`)
- MIT-friendly TextMate syntax highlighting + Dark / Light / System / Monokai / Hacker / AMOLED / GitHub themes; import `.tmTheme` or VS Code JSON themes (`include` files and `semanticTokenColors` are resolved on load)
- VS Code-style shortcuts by default (`Ctrl+P` Quick Open, `Ctrl+D` multi-cursor, `Ctrl+B` Explorer; Preferences → Shortcuts → VS Code)
- Find / replace, find next of selection (`Ctrl+F3`), find/replace in selection (`Alt+L`), find/replace in open tabs (regex, whole word), bookmarks, bracket match, multi-occurrence edit, expand/shrink selection (`Shift+Alt+Right` / `Shift+Alt+Left`)
- Compare with Saved (`Ctrl+Alt+D`) and Compare Files (`Ctrl+Alt+C`): side-by-side or unified line diff
- True multi-cursor (Preferences → Editor, on by default): independent carets, `Ctrl+Alt+Up` / `Ctrl+Alt+Down`, Alt+click, column insert (`Shift+Alt+Insert`); turn the flag off to keep `Ctrl+D` occurrence-only. Large files still skip multi-cursor
- Completions + optional stdio LSP (hover, completion docs + `completionItem/resolve`, snippets, signature help on `(`/`,` or Ctrl+Shift+Space, Problems dock Ctrl+Shift+M, F12 definition, Shift+F12 references, Ctrl+T workspace symbols with resolve for URI-only hits, outline, Ctrl+. code actions / text edits + create/rename/delete files + executeCommand, Ctrl+Shift+R rename, document formatting when no external format command, `foldingRange` / `documentHighlight` / `selectionRange` when the server advertises them)
- Optional AI ghost-text completions (default `Ctrl+Alt+Space`, configurable in Preferences → AI) via any OpenAI-compatible API (Kilo Free, Ollama, custom); Tab accepts, Esc dismisses
- Encoding / BOM / line endings preserved on save; re-decode from disk bytes (incl. UTF-16 BE)
- Read-only buffers, crash recovery for dirty/untitled tabs, live external-change watching
- Large-file guard (8 MB+): open as plain text without folding / word completion / LSP
- Per-tab word wrap; per-buffer Tabs / Spaces (detected from the file; status-bar toggle)
- Open Folder / file tree explorer (Explorer falls back to last folder or home); find/replace in folder (`Ctrl+Shift+H`)
- Favorites (File menu + tab context), Selection / Find menus, double-click empty tab strip for a new tab
- CLI open-or-create (files) or open folder; single-instance file handoff, Send To / Open With helpers
- Backup on save (`.bak`), optional autosave
- Format Document (`Shift+Alt+F`): external `$FILE` command when set, otherwise LSP `textDocument/formatting`; optional format on save

Settings and recovery live under `%APPDATA%\XPad\` by default (`settings.json`, `session.json`, `layout.json`, `recovery/`, `themes/`, `crash.log`). For a portable install, create a `XPad-data` folder beside `xpad.exe` before first launch — unpackaged builds then use that folder instead. Creating `XPad-data` does not copy existing AppData files. Microsoft Store / MSIX installs always use AppData. The main window uses a dockable layout (explorer, editor tabs, terminal); splitter positions and tool visibility are saved to `layout.json` on exit. Open document tabs come from `session.json` / your session, not from the dock layout file.

## Run

```bash
dotnet restore
dotnet build
dotnet run
dotnet test
pwsh scripts/smoke-cli.ps1
```

Open files from the shell:

```bash
dotnet run -- path\to\file.txt
dotnet run -- new-notes.txt    # empty buffer; Save creates the file
xpad --help
```

### Global `xpad` via Bun link

Point a global `xpad` command at the Release build of this checkout:

```bash
dotnet build -c Release
bun link
xpad path\to\file.txt
```

`scripts/xpad.js` launches `bin/Release/net10.0/xpad.exe`. Rebuild with `dotnet build -c Release` after code changes. A second launch still hands files to the running instance.

## Windows publish / Notepad-style integration

```powershell
pwsh scripts/publish-win-x64.ps1
pwsh scripts/install-open-with.ps1 -ExePath .\publish\win-x64\xpad.exe
```

This adds **Send to → X-Pad** and per-user **Open with** for common text/code types. It does **not** replace `notepad.exe` as the system default.

## Microsoft Store (MSIX)

Create an **MSIX- oder PWA-App** product in Partner Center (not EXE/MSI). Copy **Product identity** values (package name, `CN=…` publisher, publisher display name), then pack:

```powershell
# Local sideload (default XPad.Dev identity)
pwsh scripts/publish-msix.ps1 -Install

# Store upload — use identity from Partner Center
pwsh scripts/publish-msix.ps1 `
  -PackageName "<identity name>" `
  -Publisher "<CN=... from Partner Center>" `
  -PublisherDisplayName "<publisher display name>"
```

Requires the Windows 10/11 SDK (`makeappx` / `signtool`). Output: `publish/xpad-<version>-win-x64.msix`. The Store re-signs the package; do not attach the MSIX to GitHub Releases (zip releases stay unchanged). A Store/MSIX install skips the GitHub updater and is updated by the Store. Listing still needs screenshots, 1:1 box art, a privacy-policy URL ([site/privacy.html](https://involvex.github.io/x-pad/privacy.html)), and the IARC age rating.

Public listing: [apps.microsoft.com/detail/9p88nmm8f1wl](https://apps.microsoft.com/detail/9p88nmm8f1wl?cid=DevShareMCLPCS&hl=de-DE&gl=US) (product **9P88NMM8F1WL**).

[![Get it from Microsoft Store](https://get.microsoft.com/images/en-us%20dark.svg)](https://get.microsoft.com/installer/download/9P88NMM8F1WL?referrer=appbadge)

The docs site ([site/index.html](site/index.html)) embeds the interactive Store badge (`ms-store-badge`, product **9P88NMM8F1WL**). For plain Markdown / places that cannot load the web component, use the image badge above.

A `v*` tag (or a manual run of the [release workflow](.github/workflows/release.yml)) also packs that MSIX and submits product **9P88NMM8F1WL** via the Microsoft Store Developer CLI when these repository secrets are set: `PARTNER_CENTER_TENANT_ID`, `PARTNER_CENTER_SELLER_ID`, `PARTNER_CENTER_CLIENT_ID`, `PARTNER_CENTER_CLIENT_SECRET`. If any secret is missing, Store submit steps are skipped; zip GitHub Releases are unchanged. An in-progress submission started in the Partner Center UI blocks the release Store job until that draft is deleted in the dashboard (the submission API cannot remove portal-created drafts).

## Cut a release

```powershell
pwsh scripts/release.ps1              # patch bump (default)
pwsh scripts/release.ps1 -Bump minor
pwsh scripts/release.ps1 -Version 1.0.0
pwsh scripts/release.ps1 -DryRun
```

Updates `<Version>` in `x-pad.csproj` (About panel), `package.json`, and `CHANGELOG.md`, then commits, tags `vX.Y.Z`, and pushes. The [release workflow](.github/workflows/release.yml) builds the zips, creates the GitHub Release for that tag, and (when the Partner Center secrets above are set) submits the Store MSIX.

## Settings

Stored under `%APPDATA%\XPad\` (or `XPad-data\` beside the executable when that folder exists):

- `settings.json` — editor prefs, LSP commands, recent files, update prefs
- `session.json` — last open files + caret positions (and unsaved buffer text)
- `layout.json` — dock splitter positions and tool panel state (not open file tabs)
- `recovery/` — dirty/untitled buffer snapshots (cleared on clean exit)
- `crash.log` — unexpected UI exceptions

Preferences (`Ctrl+,`) use a sidebar: Editor, Saving, Appearance, Formatter, Language servers, AI, Shortcuts, Updates. Shortcut overrides are stored in `settings.json` (`KeyBindings`); blank/missing entries keep the built-in defaults. AI completions are off until you set a base URL / model (presets for Kilo Free and Ollama).

## Updates

**Help → Check for Updates** (and Preferences → Updates) query [GitHub Releases](https://github.com/involvex/x-pad/releases/latest). When a newer version is available you can update in place from a published install, or open the release page from a `dotnet run` / `bin\` build. Microsoft Store / MSIX installs skip this path and show that the Store handles updates.

`pwsh scripts/publish-win-x64.ps1` writes `xpad.install.json` into the publish folder so the updater downloads the matching zip (`xpad-win-x64.zip` or `xpad-win-x64-selfcontained.zip`). Startup update checks are on by default (at most once every 12 hours) and never download until you confirm.

## License

Project code is intended as a modern notepad replacement on Avalonia’s MIT stack; check third-party package licenses (Avalonia, TextMateSharp, etc.) for redistribution.
