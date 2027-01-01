# Getting started

Four ways to run X-Pad: the Microsoft Store, a release ZIP, a portable copy,
or from source. Pick one — they all share the same editor; only updates and
data-folder rules differ.

## Microsoft Store (recommended on Windows)

[![Get it from Microsoft Store](https://get.microsoft.com/images/en-us%20dark.svg)](https://get.microsoft.com/installer/download/9P88NMM8F1WL?referrer=appbadge)

- Listing: <https://apps.microsoft.com/detail/9p88nmm8f1wl> (product
  `9P88NMM8F1WL`)
- Updates are handled by the Store; the built-in GitHub updater is skipped for
  Store/MSIX installs.
- Settings always live in `%APPDATA%\XPad\` (portable mode below does not
  apply to MSIX installs).

## Release ZIP (GitHub)

Download `xpad-win-x64.zip` (framework-dependent, needs the .NET 10 runtime)
or `xpad-win-x64-selfcontained.zip` (single folder, runtime included) from
[GitHub Releases](https://github.com/involvex/x-pad/releases), unzip anywhere,
and run `xpad.exe`. No installer, no admin rights.

**Help → Check for Updates** compares against GitHub Releases and can update
in place after you confirm. Startup checks run at most once every 12 hours
and never download without confirmation.

## Portable mode (`XPad-data`)

Create a folder named `XPad-data` beside `xpad.exe` **before first launch**:

```text
my-xpad-folder\
  xpad.exe
  XPad-data\        <- create this folder
```

Unpackaged builds then keep everything in that folder instead of
`%APPDATA%\XPad\`:

| File/folder     | Contents                                                          |
| --------------- | ----------------------------------------------------------------- |
| `settings.json` | Preferences, LSP commands, recent files, shortcut overrides       |
| `session.json`  | Last open tabs, caret positions, unsaved buffer text              |
| `sessions\`     | Named session snapshots (File → Session)                          |
| `layout.json`   | Dock splitter positions and tool-panel visibility                 |
| `recovery\`     | Crash snapshots of dirty/untitled buffers (cleared on clean exit) |
| `themes\`       | Imported XML/binary `.tmTheme` / VS Code JSON themes              |
| `crash.log`     | Log of unexpected UI exceptions                                   |

Creating `XPad-data` does **not** copy existing `%APPDATA%\XPad\` files — a
portable copy starts with fresh settings. Microsoft Store / MSIX installs
ignore `XPad-data` entirely.

## From source

Needs the .NET 10 SDK:

```bash
dotnet restore
dotnet build
dotnet run
dotnet test
```

Open files or folders from the shell (open-or-create semantics):

```bash
dotnet run -- path\to\file.txt
dotnet run -- new-notes.txt    # empty buffer; Save creates the file
dotnet run -- path\to\folder   # opens the folder as a workspace
xpad --help                    # -h, /? work too
```

A second launch hands its files to the running instance instead of opening a
new window (use **File → New Window**, `Ctrl+Shift+N`, when you actually want
more than one window).

### Global `xpad` command (Bun link)

```bash
dotnet build -c Release
bun link
xpad path\to\file.txt
```

`scripts/xpad.js` launches `bin/Release/net10.0/xpad.exe`; rebuild with
`dotnet build -c Release` after code changes.

## "Send to" and "Open with"

Published builds can register themselves with Windows (per user, no admin):

```powershell
pwsh scripts/publish-win-x64.ps1
pwsh scripts/install-open-with.ps1 -ExePath .\publish\win-x64\xpad.exe
```

This adds **Send to → X-Pad** in Explorer's context menu and an **Open with**
entry for common text/code types. It does **not** replace `notepad.exe` as
the system default editor. Store installs get their own shell integration
from Windows automatically.

Tab context menus also offer **Open With** (VS Code / Cursor / Windows
Terminal) for the file in that tab.

## Uninstall

- **Microsoft Store:** uninstall like any Store app (Start menu → right-click
  → Uninstall). Leftover settings in `%APPDATA%\XPad\` can be deleted by hand.
- **Release ZIP / portable:** delete the folder you unzipped. To also remove
  shell integration, delete the **Send to → X-Pad** shortcut in
  `%APPDATA%\Microsoft\Windows\SendTo\` and the `xpad.exe` entries under
  `HKCU\Software\Classes\Applications\xpad.exe` (or just leave them — they
  are inert once the exe is gone). Delete `%APPDATA%\XPad\` (or the
  `XPad-data\` folder) to drop settings, session, and recovery data.

## Next steps

- [Keyboard shortcuts](shortcuts.md) — VS Code-style defaults, customisable in
  Preferences → Shortcuts.
- [LSP and AI](lsp-and-ai.md) — optional language servers and AI ghost text.
- [Troubleshooting](troubleshooting.md) — recovery, `crash.log`, Windows quirks.
